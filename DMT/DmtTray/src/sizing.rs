// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
// This module runs on the taskbar's XAML dispatcher, inside the existing tray session.
use super::*;
use windows::Win32::{
    Foundation::RECT,
    Graphics::Gdi::{GetMonitorInfoW, MonitorFromWindow, MONITORINFO, MONITOR_DEFAULTTONULL},
    UI::WindowsAndMessaging::{
        GetWindowRect, SetWindowPos, SWP_NOACTIVATE, SWP_NOSENDCHANGING, SWP_NOZORDER,
    },
};
use xaml::Windows::{
    Foundation::Point,
    UI::Xaml::{
        DependencyProperty, DependencyPropertyChangedCallback, Media::ScaleTransform, UIElement,
        VerticalAlignment,
    },
};

#[derive(Clone, Copy, Debug, PartialEq)]
pub(super) struct Size {
    height: u32,
    icon: u32,
    button: u32,
    small: u32,
    narrow: u32,
    tray: u32,
}

impl Size {
    pub(super) fn parse(value: &str) -> Option<Self> {
        let mut fields = value.split('/');
        let mut next = || fields.next()?.parse::<u32>().ok();
        let (height, icon, button, small, narrow, tray) =
            (next()?, next()?, next()?, next()?, next()?, next()?);
        if fields.next().is_some()
            || !(32..=96).contains(&height)
            || !(12..=64.min(height - 6)).contains(&icon)
            || !(22.max(icon + 4)..=128).contains(&button)
            || !(10..=icon).contains(&small)
            || !(18.max(small + 4)..=button).contains(&narrow)
            || !(65..=(height * 100 + 24) / 48).contains(&tray)
        {
            return None;
        }
        Some(Self {
            height,
            icon,
            button,
            small,
            narrow,
            tray,
        })
    }

    fn dimensions(&self, original: f64) -> (f64, f64) {
        if original > 0.0 && original <= 18.0 {
            (self.small.into(), self.narrow.into())
        } else {
            (self.icon.into(), self.button.into())
        }
    }
}

// Preserve unset local values too. Assigning the old effective value would prevent
// future theme and DPI changes from flowing through Windows' styles.
#[derive(Default)]
struct Changes(
    Vec<(
        Weak<FrameworkElement>,
        DependencyProperty,
        Option<IInspectable>,
    )>,
);
impl Changes {
    fn save(&mut self, element: &FrameworkElement, prop: DependencyProperty) -> Result<()> {
        let old = element.ReadLocalValue(&prop)?;
        let original = (old != DependencyProperty::UnsetValue()?).then_some(old);
        self.0.push((element.downgrade()?, prop, original));
        Ok(())
    }

    fn height(&mut self, e: &FrameworkElement, height: f64) -> Result<()> {
        if e.MinHeight()? > height {
            self.save(e, FrameworkElement::MinHeightProperty()?)?;
            e.SetMinHeight(height)?;
        }
        if e.MaxHeight()? < height {
            self.save(e, FrameworkElement::MaxHeightProperty()?)?;
            e.SetMaxHeight(height)?;
        }
        self.save(e, FrameworkElement::HeightProperty()?)?;
        e.SetHeight(height)
    }

    // The shell updates Height after WM_SIZE. Keep the measure pass bounded
    // while the profile is active, even if that late write uses 48 again.
    fn fixed_height(&mut self, e: &FrameworkElement, height: f64) -> Result<()> {
        self.save(e, FrameworkElement::MinHeightProperty()?)?;
        self.save(e, FrameworkElement::MaxHeightProperty()?)?;
        self.save(e, FrameworkElement::HeightProperty()?)?;
        e.SetMinHeight(height)?;
        e.SetMaxHeight(height)?;
        e.SetHeight(height)
    }

    fn width(&mut self, e: &FrameworkElement, width: f64) -> Result<()> {
        if e.MinWidth()? > width {
            self.save(e, FrameworkElement::MinWidthProperty()?)?;
            e.SetMinWidth(width)?;
        }
        if e.MaxWidth()? < width {
            self.save(e, FrameworkElement::MaxWidthProperty()?)?;
            e.SetMaxWidth(width)?;
        }
        self.save(e, FrameworkElement::WidthProperty()?)?;
        e.SetWidth(width)
    }

    fn scale(&mut self, element: &FrameworkElement, factor: f64, x: f32) -> Result<()> {
        let scale = ScaleTransform::new()?;
        scale.SetScaleX(factor)?;
        scale.SetScaleY(factor)?;
        self.save(element, UIElement::RenderTransformOriginProperty()?)?;
        self.save(element, UIElement::RenderTransformProperty()?)?;
        element.SetRenderTransformOrigin(Point { X: x, Y: 0.5 })?;
        element.SetRenderTransform(&scale)
    }

    // Transform the native tray as a single hit-tested subtree. This includes
    // app icons, chevron, language, network, audio, battery, date, clock and bell.
    fn tray(&mut self, tray: &FrameworkElement, size: Size) -> Result<()> {
        let factor = size.tray as f64 / 100.0;
        let mut margin = tray.Margin()?;
        margin.Left += tray.ActualWidth()? * (factor - 1.0);
        let inset = (size.height as f64 - 48.0) / 2.0;
        margin.Top += inset;
        margin.Bottom += inset;
        self.save(tray, FrameworkElement::MarginProperty()?)?;
        tray.SetMargin(margin)?;
        self.save(tray, FrameworkElement::VerticalAlignmentProperty()?)?;
        tray.SetVerticalAlignment(VerticalAlignment::Center)?;
        self.fixed_height(tray, 48.0)?;
        if size.tray != 100 {
            self.scale(tray, factor, 1.0)?;
        }
        Ok(())
    }
}
impl Drop for Changes {
    fn drop(&mut self) {
        for (weak, prop, value) in self.0.drain(..).rev() {
            if let Some(element) = weak.upgrade() {
                let _ = match value {
                    Some(v) => element.SetValue(&prop, &v),
                    None => element.ClearValue(&prop),
                };
            }
        }
    }
}

fn class(node: &impl Interface) -> String {
    node.cast::<IInspectable>()
        .and_then(|i| i.GetRuntimeClassName())
        .unwrap_or_default()
        .to_string_lossy()
}

fn ancestor(area: &ItemsControl, name: &str) -> Result<FrameworkElement> {
    let mut node = area.cast::<DependencyObject>()?;
    for _ in 0..40 {
        if class(&node) == name {
            return node.cast();
        }
        node = Tree::GetParent(&node)?;
    }
    Err(E_POINTER.into())
}

fn children(node: &FrameworkElement) -> impl Iterator<Item = FrameworkElement> + '_ {
    (0..Tree::GetChildrenCount(node).unwrap_or(0).min(512))
        .filter_map(move |i| Tree::GetChild(node, i).and_then(|c| c.cast()).ok())
}

fn start_icon(node: &FrameworkElement, depth: u8) -> Option<FrameworkElement> {
    if depth == 0 {
        return None;
    }
    children(node).find_map(|child| {
        if child.Name().unwrap_or_default() == "Icon" {
            Some(child)
        } else {
            start_icon(&child, depth - 1)
        }
    })
}

fn find_buttons(
    node: &FrameworkElement,
    depth: u8,
    out: &mut Vec<(FrameworkElement, FrameworkElement)>,
    start: &mut Option<(FrameworkElement, FrameworkElement)>,
) {
    if depth == 0 || out.len() >= 512 {
        return;
    }
    match class(node).as_str() {
        "SystemTray.SystemTrayFrame" => return,
        "Taskbar.ExperienceToggleButton"
            if node.Name().unwrap_or_default() == "LaunchListButton"
                || Props::GetAutomationId(node).unwrap_or_default() == "StartButton" =>
        {
            if let Some(icon) = start_icon(node, 7) {
                *start = Some((node.clone(), icon));
            }
            return;
        }
        "Taskbar.TaskListButton" | "Taskbar.TaskListLabeledButton" => {
            for panel in children(node).filter(|e| e.Name().unwrap_or_default() == "IconPanel") {
                if let Some(icon) =
                    children(&panel).find(|e| e.Name().unwrap_or_default() == "Icon")
                {
                    out.push((node.clone(), icon));
                    return;
                }
            }
        }
        _ => {}
    }
    for child in children(node) {
        find_buttons(&child, depth - 1, out, start);
    }
}

// Start uses an animated visual rather than a normal app image. Scale its
// glyph around its center without changing the animation or the hit target.
struct Start {
    icon: Weak<FrameworkElement>,
    _changes: Changes,
}
impl Start {
    fn new(button: &FrameworkElement, icon: &FrameworkElement, size: Size) -> Result<Self> {
        let mut changes = Changes::default();
        changes.height(button, size.height as f64)?;
        changes.scale(icon, size.icon as f64 / 24.0, 0.5)?;
        Ok(Self {
            icon: icon.downgrade()?,
            _changes: changes,
        })
    }
}

struct Button {
    icon: Weak<FrameworkElement>,
    width: f64,
    token: i64,
    changes: Changes,
}
impl Button {
    fn new(button: &FrameworkElement, icon: &FrameworkElement, size: Size) -> Result<Self> {
        let original = icon.Width()?;
        let (mut width, extent) = size.dimensions(if original.is_finite() {
            original
        } else {
            icon.ActualWidth()?
        });
        let mut changes = Changes::default();
        // Narrowing just the image leaves the overlay badge at the old
        // coordinates. Keep the native panel layout and scale it as a unit.
        let panel = Tree::GetParent(icon)
            .and_then(|e| e.cast::<FrameworkElement>())
            .ok();
        let compact = panel.filter(|p| {
            p.Name().unwrap_or_default() == "IconPanel"
                && button.ActualWidth().unwrap_or_default() <= 64.0
                && original == 24.0
                && width < original
                && extent < 44.0
        });
        if let Some(panel) = compact {
            let mut margin = panel.Margin()?;
            margin.Left += (extent - 44.0) / 2.0;
            margin.Right += (extent - 44.0) / 2.0;
            margin.Top += (size.height as f64 - 48.0) / 2.0;
            margin.Bottom += (size.height as f64 - 48.0) / 2.0;
            changes.save(&panel, FrameworkElement::MarginProperty()?)?;
            panel.SetMargin(margin)?;
            changes.width(&panel, 44.0)?;
            changes.height(&panel, 48.0)?;
            changes.scale(&panel, width / original, 0.5)?;
            width = original;
        } else {
            changes.height(icon, width)?;
            changes.width(icon, width)?;
        }
        // Do not truncate labelled (ungrouped) buttons.
        if button.ActualWidth()? <= 64.0 {
            changes.width(button, extent)?;
        }
        changes.height(button, size.height as f64)?;
        let weak = icon.downgrade()?;
        let callback = DependencyPropertyChangedCallback::new(|_, _| {
            queue_refresh();
            Ok(())
        });
        let token =
            icon.RegisterPropertyChangedCallback(&FrameworkElement::WidthProperty()?, &callback)?;
        Ok(Self {
            icon: weak,
            width,
            token,
            changes,
        })
    }
    fn current(&mut self) -> bool {
        let Some(icon) = self.icon.upgrade() else {
            return false;
        };
        if !icon.IsLoaded().unwrap_or(false) {
            return false;
        }
        if icon.Width().ok() != Some(self.width) {
            // The shell changed posture. Keep its new dimensions as the baseline.
            self.changes.0.retain(|(weak, prop, _)| {
                weak.upgrade().as_ref() != Some(&icon)
                    || (Some(prop) != FrameworkElement::WidthProperty().ok().as_ref()
                        && Some(prop) != FrameworkElement::HeightProperty().ok().as_ref())
            });
            return false;
        }
        true
    }
}
impl Drop for Button {
    fn drop(&mut self) {
        if let (Some(icon), Ok(prop)) = (self.icon.upgrade(), FrameworkElement::WidthProperty()) {
            let _ = icon.UnregisterPropertyChangedCallback(&prop, self.token);
        }
    }
}

// The taskbar HWND and the monitor's work area have separate owners.
// Change only the bottom edge, and release it only if it is still ours.
struct Dock {
    hwnd: HWND,
    before: RECT,
    after: RECT,
    screen: RECT,
    work: RECT,
}
impl Dock {
    fn rect(hwnd: HWND) -> Result<RECT> {
        let mut rect = RECT::default();
        unsafe {
            GetWindowRect(hwnd, &mut rect)?;
        }
        Ok(rect)
    }
    fn monitor(hwnd: HWND) -> Result<MONITORINFO> {
        let mut info = MONITORINFO {
            cbSize: std::mem::size_of::<MONITORINFO>() as u32,
            ..Default::default()
        };
        unsafe {
            GetMonitorInfoW(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONULL), &mut info).ok()?;
        }
        Ok(info)
    }
    fn set(hwnd: HWND, rect: RECT) -> Result<()> {
        unsafe {
            SetWindowPos(
                hwnd,
                None,
                rect.left,
                rect.top,
                rect.right - rect.left,
                rect.bottom - rect.top,
                // Explorer otherwise replaces our height with its default in
                // WM_WINDOWPOSCHANGING. WM_SIZE still resizes the XAML host.
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSENDCHANGING,
            )
        }
    }
    fn new(window: usize, height: i32) -> Result<Self> {
        if !is_taskbar(window) {
            return Err(E_POINTER.into());
        }
        let hwnd = HWND(window as _);
        let before = Self::rect(hwnd)?;
        let info = Self::monitor(hwnd)?;
        let monitor = info.rcMonitor;
        if before.left != monitor.left
            || before.right != monitor.right
            || before.bottom != monitor.bottom
            || before.bottom - before.top < 16
            || !(16..=576).contains(&height)
            || monitor.bottom - height <= info.rcWork.top
            || (!cfg!(test) && info.rcWork.bottom != before.top)
        {
            return Err(E_POINTER.into());
        }
        let after = RECT {
            top: before.bottom - height,
            ..before
        };
        let dock = Self {
            hwnd,
            before,
            after,
            screen: monitor,
            work: info.rcWork,
        };
        dock.ensure()?;
        Ok(dock)
    }
    fn reserved(&self) -> RECT {
        RECT {
            bottom: self.after.top,
            ..self.work
        }
    }
    fn ensure(&self) -> Result<()> {
        let actual = Self::rect(self.hwnd)?;
        let info = Self::monitor(self.hwnd)?;
        if info.rcMonitor != self.screen
            || !is_taskbar(self.hwnd.0 as usize)
            || (actual != self.before && actual != self.after)
            || (info.rcWork != self.work && info.rcWork != self.reserved())
        {
            return Err(E_POINTER.into());
        }
        if actual != self.after {
            Self::set(self.hwnd, self.after)?;
            if Self::rect(self.hwnd)? != self.after {
                return Err(E_POINTER.into());
            }
        }
        if !cfg!(test) && info.rcWork != self.reserved() {
            set_work_area(self.work, self.reserved())?;
        }
        Ok(())
    }
    fn matches(&self) -> bool {
        Self::rect(self.hwnd).ok() == Some(self.after)
            && Self::monitor(self.hwnd).is_ok_and(|m| m.rcWork.bottom == self.after.top)
    }
}
impl Drop for Dock {
    fn drop(&mut self) {
        if self.before == self.after || !is_taskbar(self.hwnd.0 as usize) {
            return;
        }
        let Ok(info) = Self::monitor(self.hwnd) else {
            return;
        };
        if info.rcMonitor != self.screen {
            return;
        }
        if Self::rect(self.hwnd).ok() == Some(self.after) {
            let _ = Self::set(self.hwnd, self.before);
        }
        if !cfg!(test) && info.rcWork == self.reserved() {
            let _ = set_work_area(self.reserved(), self.work);
        }
    }
}

// SPI_SETWORKAREA applies to the monitor containing the rectangle. Do not
// persist it or broadcast WM_SETTINGCHANGE, which resets Explorer's bars.
// Resize maximized windows and bottom tiles already touching the old edge.
fn set_work_area(before: RECT, mut after: RECT) -> Result<()> {
    use windows::Win32::{Foundation::LPARAM, UI::WindowsAndMessaging::*};
    unsafe {
        SystemParametersInfoW(
            SPI_SETWORKAREA,
            0,
            Some(std::ptr::from_mut(&mut after).cast()),
            Default::default(),
        )?;
        let change = (before, after);
        EnumWindows(
            Some(fit_work_area),
            LPARAM(std::ptr::from_ref(&change) as isize),
        )?;
    }
    Ok(())
}

fn fills_work_area(frame: RECT, work: RECT) -> bool {
    frame.left.abs_diff(work.left) <= 1
        && frame.right.abs_diff(work.right) <= 1
        && frame.top.abs_diff(work.top) <= 1
        && frame.bottom.abs_diff(work.bottom) <= 1
}

fn bottom_tile(frame: RECT, work: RECT) -> bool {
    frame.left >= work.left - 1
        && frame.right <= work.right + 1
        && frame.left < frame.right
        && frame.top >= work.top - 1
        && frame.top < frame.bottom
        && frame.bottom.abs_diff(work.bottom) <= 1
}

unsafe extern "system" fn fit_work_area(
    hwnd: HWND,
    param: windows::Win32::Foundation::LPARAM,
) -> BOOL {
    use windows::Win32::{Graphics::Dwm::*, UI::WindowsAndMessaging::*};
    // EnumWindows calls synchronously while the stack pair is alive.
    let (before, after) = *(param.0 as *const (RECT, RECT));
    let maximized = IsZoomed(hwnd).as_bool();
    if IsWindowVisible(hwnd).as_bool()
        && !IsIconic(hwnd).as_bool()
        && (maximized || IsWindowArranged(hwnd).as_bool())
    {
        let mut frame = RECT::default();
        let mut raw = RECT::default();
        if DwmGetWindowAttribute(
            hwnd,
            DWMWA_EXTENDED_FRAME_BOUNDS,
            std::ptr::from_mut(&mut frame).cast(),
            std::mem::size_of::<RECT>() as u32,
        )
        .is_ok()
            && (if maximized {
                fills_work_area(frame, before)
            } else {
                bottom_tile(frame, before)
            })
            && after.bottom > frame.top
            && GetWindowRect(hwnd, &mut raw).is_ok()
        {
            let _ = SetWindowPos(
                hwnd,
                None,
                0,
                0,
                raw.right - raw.left,
                raw.bottom - raw.top + after.bottom - frame.bottom,
                SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS,
            );
        }
    }
    BOOL(1)
}

fn is_taskbar(window: usize) -> bool {
    // Unit tests can only resize the fixture owned by their own process.
    #[cfg(test)]
    {
        let mut pid = 0;
        unsafe {
            windows::Win32::UI::WindowsAndMessaging::GetWindowThreadProcessId(
                HWND(window as _),
                Some(&mut pid),
            );
        }
        pid == std::process::id() && window_class(window) == "Static"
    }
    #[cfg(not(test))]
    matches!(
        window_class(window).as_str(),
        "Shell_TrayWnd" | "Shell_SecondaryTrayWnd"
    )
}

pub(super) struct Layout {
    pub(super) size: Size,
    frame: FrameworkElement,
    tray: FrameworkElement,
    tray_width: f64,
    area: ItemsControl,
    start: Option<Start>,
    buttons: HashMap<usize, Button>,
    _changes: Changes,
    dock: Dock,
    scale: f64,
}
impl Layout {
    pub(super) fn new(window: usize, area: &ItemsControl, size: Size) -> Result<Self> {
        let frame = ancestor(area, "Taskbar.TaskbarFrame")?;
        let tray = ancestor(area, "SystemTray.SystemTrayFrame")?;
        let tray_width = tray.ActualWidth()?;
        let scale = frame.XamlRoot()?.RasterizationScale()?;
        let dock = Dock::new(window, (size.height as f64 * scale).round() as i32)?;
        let mut changes = Changes::default();
        // The content host can retain 48 logical pixels even when the HWND
        // shrinks. Centering a shorter frame inside it clips the bottom row.
        let parent = Tree::GetParent(&frame)?.cast::<FrameworkElement>()?;
        changes.fixed_height(&parent, size.height.into())?;
        changes.save(&frame, FrameworkElement::VerticalAlignmentProperty()?)?;
        frame.SetVerticalAlignment(VerticalAlignment::Top)?;
        changes.tray(&tray, size)?;
        changes.fixed_height(&frame, size.height.into())?;
        for child in children(&frame).filter(|e| e.Name().unwrap_or_default() == "RootGrid") {
            changes.fixed_height(&child, size.height.into())?;
            changes.save(&child, FrameworkElement::VerticalAlignmentProperty()?)?;
            child.SetVerticalAlignment(VerticalAlignment::Top)?;
        }
        Ok(Self {
            size,
            frame,
            tray,
            tray_width,
            area: area.clone(),
            start: None,
            buttons: HashMap::new(),
            _changes: changes,
            dock,
            scale,
        })
    }
    pub(super) fn owns(&self, area: &ItemsControl) -> bool {
        self.area == *area
            && self.frame.IsLoaded().unwrap_or(false)
            && self
                .frame
                .XamlRoot()
                .and_then(|root| root.RasterizationScale())
                .ok()
                == Some(self.scale)
    }
    pub(super) fn update(&mut self) -> Result<bool> {
        self.dock.ensure()?;
        let height = self.size.height as f64;
        if self.frame.Height()? != height {
            self.frame.SetHeight(height)?;
        }
        if self.tray.Height()? != 48.0 {
            self.tray.SetHeight(48.0)?;
        }
        // A visibility rule or a newly registered app can change the width
        // without changing the requested scale or recreating the tray.
        let width = self.tray.ActualWidth()?;
        if (width - self.tray_width).abs() > 0.5 && self.size.tray != 100 {
            let mut margin = self.tray.Margin()?;
            margin.Left += (width - self.tray_width) * (self.size.tray as f64 / 100.0 - 1.0);
            self.tray.SetMargin(margin)?;
            self.tray_width = width;
        }
        self.buttons.retain(|_, b| b.current());
        let mut pairs = vec![];
        let mut start = None;
        find_buttons(&self.frame, 32, &mut pairs, &mut start);
        if let Some((button, icon)) = start {
            if self.start.as_ref().and_then(|s| s.icon.upgrade()).as_ref() != Some(&icon) {
                self.start = None;
                self.start = Some(Start::new(&button, &icon, self.size)?);
            }
        } else {
            self.start = None;
        }
        let mut complete = self.start.is_some();
        for (button, icon) in pairs {
            if let std::collections::hash_map::Entry::Vacant(slot) =
                self.buttons.entry(icon.as_raw() as usize)
            {
                match Button::new(&button, &icon, self.size) {
                    Ok(value) => {
                        slot.insert(value);
                    }
                    Err(_) => complete = false,
                }
            }
        }
        self.frame.UpdateLayout()?;
        Ok(complete
            && self.dock.matches()
            && (self.frame.ActualHeight()? - self.size.height as f64).abs() < 1.0)
    }
}

// Defer tree traversal until Windows finishes inserting a button. Coalesce the
// whole burst on the UI dispatcher and ignore changes raised by our own writes.
pub(super) fn queue_refresh() {
    UI.with(|cell| {
        let Ok(mut ui) = cell.try_borrow_mut() else {
            return;
        };
        if ui.refresh_queued || ui.layouts.is_empty() {
            return;
        }
        let Some(dispatcher) = ui
            .layouts
            .values()
            .next()
            .and_then(|l| l.frame.Dispatcher().ok())
        else {
            return;
        };
        let handler = DispatchedHandler::new(|| {
            UI.with(|cell| {
                if let Ok(mut ui) = cell.try_borrow_mut() {
                    ui.refresh_queued = false;
                    for layout in ui.layouts.values_mut() {
                        let _ = layout.update();
                    }
                }
            });
            Ok(())
        });
        ui.refresh_queued = dispatcher
            .RunAsync(CoreDispatcherPriority::Low, &handler)
            .is_ok();
    });
}

#[cfg(test)]
mod tests {
    use super::*;
    use xaml::Windows::UI::Xaml::{Controls::Grid, Hosting::WindowsXamlManager};

    #[test]
    fn only_resize_maximized_frames_filling_the_old_monitor_work_area() {
        let left = RECT {
            left: -2560,
            right: 0,
            top: 0,
            bottom: 1368,
        };
        assert!(fills_work_area(left, left));
        assert!(fills_work_area(
            RECT {
                bottom: 1367,
                ..left
            },
            left
        ));
        assert!(!fills_work_area(
            RECT {
                bottom: 1440,
                ..left
            },
            left
        ));
        assert!(!fills_work_area(
            RECT {
                left: -1280,
                ..left
            },
            left
        ));
        assert!(!fills_work_area(
            RECT {
                left: 0,
                right: 2560,
                ..left
            },
            left
        ));
        assert!(!fills_work_area(RECT { top: 12, ..left }, left));
    }

    #[test]
    fn snapped_bottom_tiles_follow_changes_in_both_directions() {
        let old = RECT {
            left: -2560,
            right: 0,
            top: 0,
            bottom: 1368,
        };
        let new = RECT {
            bottom: 1371,
            ..old
        };
        let half = RECT {
            right: -1280,
            ..old
        };
        let lower = RECT { top: 684, ..half };
        assert!(bottom_tile(half, old));
        assert!(bottom_tile(lower, old));
        assert!(bottom_tile(
            RECT {
                bottom: 1371,
                ..lower
            },
            new
        ));
        assert!(!bottom_tile(
            RECT {
                bottom: 684,
                ..half
            },
            old
        ));
        assert!(!bottom_tile(
            RECT {
                left: 0,
                right: 1280,
                ..old
            },
            old
        ));
        assert!(!bottom_tile(half, new));
    }

    #[test]
    fn resize_and_restore_only_the_hidden_test_window() -> Result<()> {
        use windows::Win32::UI::WindowsAndMessaging::{CreateWindowExW, DestroyWindow, WS_POPUP};
        let window = unsafe {
            CreateWindowExW(
                Default::default(),
                w!("STATIC"),
                w!(""),
                WS_POPUP,
                0,
                0,
                16,
                16,
                None,
                None,
                None,
                None,
            )?
        };
        let mut rect = Dock::monitor(window)?.rcMonitor;
        rect.top = rect.bottom - 72;
        Dock::set(window, rect)?;
        {
            let _change = Dock::new(window.0 as usize, 53)?;
            assert_eq!(Dock::rect(window)?.top, rect.bottom - 53);
        }
        assert_eq!(Dock::rect(window)?, rect);
        rect.left += 40;
        Dock::set(window, rect)?;
        assert!(Dock::new(window.0 as usize, 53).is_err());
        assert_eq!(Dock::rect(window)?, rect);
        unsafe {
            DestroyWindow(window)?;
        }
        Ok(())
    }

    #[test]
    fn independent_of_tray_visibility() {
        let size = Size::parse("35/18/32/12/23/73").unwrap();
        let no_filter = Panel::parse("101:-::35/18/32/12/23/73").unwrap();
        let filtered = Panel::parse("202:0:101:35/18/32/12/23/73").unwrap();
        assert!(!no_filter.tray && filtered.tray);
        assert_eq!(no_filter.size, Some(size));
        assert_eq!(filtered.size, no_filter.size);
        assert_eq!(filtered.icons, vec![true, false, true]);
        assert_eq!(size.dimensions(24.0), (18.0, 32.0));
        assert_eq!(size.dimensions(16.0), (12.0, 23.0));
        assert!(Panel::parse("202:-:1").is_none());
        assert!(Panel::parse("202:1:10:48/24/44/16/32/100:extra").is_none());
    }

    #[test]
    fn reject_invalid_sizes() {
        for input in [
            "",
            "48/24/44/16/32",
            "0/24/44/16/32/100",
            "48/44/44/16/32/100",
            "34/16/28/12/24/100",
            "48/24/44/16/32/0",
            "48/24/44/16/32/100/0",
            "48/24/44/25/32/100",
            "48/24/44/16/50/100",
            "48/24/44/16/32/-1",
        ] {
            assert!(Size::parse(input).is_none(), "{input}");
        }
    }

    // This test only creates controls in the test process. It never attaches to Explorer.
    #[test]
    #[ignore = "Run installer/Test-Tray.ps1 to provide the Windows XAML host manifest"]
    fn restore_real_xaml_properties() -> Result<()> {
        unsafe {
            CoInitializeEx(None, COINIT_APARTMENTTHREADED).ok()?;
        }
        let manager = WindowsXamlManager::InitializeForCurrentThread()?;
        {
            let target = ItemsControl::new()?;
            let mut saved = Saved {
                control: target.clone(),
                source: IVectorView::<IInspectable>::from(Vec::new()).cast()?,
                visibility: Visibility::Visible,
                projection: None,
            };
            let first = IVectorView::<IInspectable>::from(Vec::new()).cast::<IInspectable>()?;
            let second = IVectorView::<IInspectable>::from(Vec::new()).cast::<IInspectable>()?;
            saved.update_secondary(&[first.clone(), second.clone()])?;
            let source = target.ItemsSource()?;
            assert_eq!(target.Items()?.Size()?, 2);
            for _ in 0..100 {
                saved.update_secondary(std::slice::from_ref(&second))?;
                assert_eq!(target.Items()?.Size()?, 1);
                assert_eq!(target.Items()?.GetAt(0)?, second);
                saved.update_secondary(&[second.clone(), first.clone()])?;
                saved.update_secondary(&[first.clone(), second.clone()])?;
                assert_eq!(source, target.ItemsSource()?);
                assert_eq!(target.Items()?.GetAt(0)?, first);
                assert_eq!(target.Items()?.GetAt(1)?, second);
            }
            let tray = Grid::new()?.cast::<FrameworkElement>()?;
            let button = Grid::new()?.cast::<FrameworkElement>()?;
            let icon = Grid::new()?.cast::<FrameworkElement>()?;
            icon.SetWidth(24.0)?;
            icon.SetHeight(24.0)?;
            let initial = tray.Margin()?;
            let initial_alignment = tray.VerticalAlignment()?;
            let start = Grid::new()?.cast::<FrameworkElement>()?;
            let glyph = Grid::new()?.cast::<FrameworkElement>()?;
            let size = Size::parse("35/18/32/12/23/73").unwrap();
            for _ in 0..100 {
                {
                    let mut changes = Changes::default();
                    changes.tray(&tray, size)?;
                    assert_eq!(tray.VerticalAlignment()?, VerticalAlignment::Center);
                    let _start = Start::new(&start, &glyph, size)?;
                    assert!(start.Width()?.is_nan());
                    assert_eq!(start.Height()?, 35.0);
                    let glyph_scale = glyph.RenderTransform()?.cast::<ScaleTransform>()?;
                    assert_eq!(glyph_scale.ScaleX()?, 0.75);
                    assert_eq!(glyph_scale.ScaleY()?, 0.75);
                    let _button = Button::new(&button, &icon, size)?;
                    assert_eq!(button.Width()?, 32.0);
                    assert_eq!(button.Height()?, 35.0);
                    assert_eq!(icon.Height()?, 18.0);
                    assert_eq!(icon.Width()?, 18.0);
                    let scale = tray.RenderTransform()?.cast::<ScaleTransform>()?;
                    assert!((scale.ScaleX()? - 0.73).abs() < 1e-6);
                    assert!((scale.ScaleY()? - 0.73).abs() < 1e-6);
                }
                assert_eq!(icon.Width()?, 24.0);
                assert_eq!(icon.Height()?, 24.0);
                assert!(button.Width()?.is_nan() && button.Height()?.is_nan());
                assert_eq!(tray.Margin()?, initial);
                assert_eq!(tray.VerticalAlignment()?, initial_alignment);
                assert!(start.Width()?.is_nan() && start.Height()?.is_nan());
                assert!(tray.Height()?.is_nan());
            }
        }
        manager.Close()?;
        unsafe {
            CoUninitialize();
        }
        Ok(())
    }
}
