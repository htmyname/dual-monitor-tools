// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
// Windows SDK interfaces follow xamlOM.h and windows.ui.xaml.hosting.desktopwindowxamlsource.h.
#![allow(non_snake_case)]
#[allow(
    non_snake_case,
    non_upper_case_globals,
    non_camel_case_types,
    dead_code,
    unused_imports,
    clippy::all
)]
mod xaml {
    include!(concat!(env!("OUT_DIR"), "/xaml.rs"));
}
use std::ffi::c_void;
use std::io::Write;
use windows::Win32::Foundation::{
    CLASS_E_CLASSNOTAVAILABLE, CLASS_E_NOAGGREGATION, E_NOINTERFACE, E_POINTER, S_FALSE, S_OK,
};
use windows::Win32::System::Com::*;
use windows::Win32::System::Ole::*;
use windows_core::*;
use xaml::Windows::UI::Xaml::FrameworkElement;
mod sizing;

const CLASS: GUID = GUID::from_u128(0x27be436e_efc1_4a57_868e_58ad25c9bc64);
#[repr(C)]
#[derive(Copy, Clone)]
struct Relation {
    parent: u64,
    child: u64,
    index: u32,
}
#[repr(C)]
#[derive(Copy, Clone)]
struct SourceInfo {
    file: *const u16,
    line: u32,
    column: u32,
    position: u32,
    hash: *const u16,
}
#[repr(C)]
#[derive(Copy, Clone)]
struct Element {
    id: u64,
    info: SourceInfo,
    class: *const u16,
    name: *const u16,
    count: u32,
}
#[interface("aa7a8931-80e4-4fec-8f3b-553f87b4966e")]
unsafe trait ITreeCallback: IUnknown {
    fn OnVisualTreeChange(&self, relation: Relation, element: Element, change: i32) -> HRESULT;
}
#[interface("bad9eb88-ae77-4397-b948-5fa2db0a19ea")]
unsafe trait ITreeCallback2: ITreeCallback {
    fn OnElementStateChanged(&self, handle: u64, state: i32, context: *const u16) -> HRESULT;
}
#[interface("a593b11a-d17f-48bb-8f66-83910731c8a5")]
unsafe trait ITreeService: IUnknown {
    fn AdviseVisualTreeChange(&self, listener: *mut c_void) -> HRESULT;
    fn UnadviseVisualTreeChange(&self, listener: *mut c_void) -> HRESULT;
}
#[interface("18c9e2b6-3f43-4116-9f2b-ff935d7770d2")]
unsafe trait IDiagnostics: IUnknown {
    fn GetDispatcher(&self, out: *mut *mut c_void) -> HRESULT;
    fn GetUiLayer(&self, out: *mut *mut c_void) -> HRESULT;
    fn GetApplication(&self, out: *mut *mut c_void) -> HRESULT;
    fn GetIInspectableFromHandle(&self, id: u64, out: *mut *mut c_void) -> HRESULT;
}
use windows::Win32::{
    Foundation::HWND,
    UI::WindowsAndMessaging::{GetAncestor, GA_ROOT},
};
use xaml::Windows::UI::Xaml::{
    Automation::AutomationProperties as Props, Controls::ItemsControl,
    Hosting::DesktopWindowXamlSource, Media::VisualTreeHelper as Tree,
};
#[interface("3cbcf1bf-2f76-4e9c-96ab-e84b37972554")]
unsafe trait IXamlHost: IUnknown {
    fn AttachToWindow(&self, w: *mut c_void) -> HRESULT;
    fn GetWindowHandle(&self, out: *mut *mut c_void) -> HRESULT;
}
fn host_info(object: &IInspectable) -> Result<(usize, usize)> {
    let host = object.cast::<IXamlHost>()?;
    let mut hwnd = std::ptr::null_mut();
    unsafe {
        host.GetWindowHandle(&mut hwnd).ok()?;
    }
    let top = unsafe { GetAncestor(HWND(hwnd), GA_ROOT) };
    let root = object
        .cast::<DesktopWindowXamlSource>()?
        .Content()?
        .XamlRoot()?;
    Ok((root.as_raw() as usize, top.0 as usize))
}

use std::{
    cell::RefCell,
    collections::HashMap,
    sync::{Arc, Mutex},
};
use windows::Win32::UI::WindowsAndMessaging::GetClassNameW;
use xaml::Windows::UI::{
    Core::{CoreDispatcher, CoreDispatcherPriority, DispatchedHandler},
    Xaml::{DependencyObject, Visibility},
};

#[derive(Default)]
struct Ui {
    roots: HashMap<usize, usize>,
    areas: HashMap<usize, ItemsControl>,
    quick: HashMap<usize, ItemsControl>,
    saved: Vec<Saved>,
    entries: Vec<Entry>,
    overflow: Option<FrameworkElement>,
    layouts: HashMap<usize, sizing::Layout>,
    refresh_queued: bool,
}
thread_local! {static UI:RefCell<Ui>=RefCell::new(Ui::default());}
fn window_class(hwnd: usize) -> String {
    let mut name = [0u16; 64];
    let len = unsafe { GetClassNameW(HWND(hwnd as *mut c_void), &mut name) };
    String::from_utf16_lossy(&name[..len.max(0) as usize])
}
fn walk(node: &DependencyObject, depth: u32, icons: &mut Vec<FrameworkElement>) {
    if depth == 0 {
        return;
    }
    if node
        .cast::<IInspectable>()
        .and_then(|i| i.GetRuntimeClassName())
        .unwrap_or_default()
        == "SystemTray.NotifyIconView"
    {
        if let Ok(icon) = node.cast::<FrameworkElement>() {
            icons.push(icon);
        }
        return;
    }
    for index in 0..Tree::GetChildrenCount(node).unwrap_or(0).min(256) {
        if let Ok(child) = Tree::GetChild(node, index) {
            walk(&child, depth - 1, icons);
        }
    }
}
fn icon_views(root: &impl Interface) -> Vec<FrameworkElement> {
    let mut icons = vec![];
    if let Ok(node) = root.cast::<DependencyObject>() {
        walk(&node, 16, &mut icons);
    }
    icons
}
type Dispatcher = Arc<Mutex<Option<AgileReference<CoreDispatcher>>>>;
#[implement(ITreeCallback2)]
struct Watch {
    diag: AgileReference<IDiagnostics>,
    dispatcher: Dispatcher,
}
impl ITreeCallback2_Impl for Watch_Impl {
    unsafe fn OnElementStateChanged(&self, _: u64, _: i32, _: *const u16) -> HRESULT {
        S_OK
    }
}
impl ITreeCallback_Impl for Watch_Impl {
    unsafe fn OnVisualTreeChange(&self, _: Relation, e: Element, change: i32) -> HRESULT {
        let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
            if change != 0 || e.class.is_null() {
                return;
            }
            let ty = PCWSTR(e.class).to_string().unwrap_or_default();
            if matches!(
                ty.as_str(),
                "Taskbar.TaskListButton"
                    | "Taskbar.TaskListLabeledButton"
                    | "Taskbar.TaskListButtonPanel"
                    | "SystemTray.NotifyIconView"
            ) || (!e.name.is_null() && PCWSTR(e.name).as_wide() == w!("Icon").as_wide())
            {
                sizing::queue_refresh();
                return;
            }
            if !matches!(
                ty.as_str(),
                "Windows.UI.Xaml.Hosting.DesktopWindowXamlSource"
                    | "SystemTray.NotificationAreaIcons"
                    | "SystemTray.NotificationAreaOverflow"
                    | "SystemTray.OmniButton"
            ) {
                return;
            }
            let _ = self.capture(&ty, e.id);
        }));
        S_OK
    }
}
impl Watch_Impl {
    fn capture(&self, ty: &str, id: u64) -> Result<()> {
        let d = self.diag.resolve()?;
        let mut raw = std::ptr::null_mut();
        unsafe {
            d.GetIInspectableFromHandle(id, &mut raw).ok()?;
        }
        if raw.is_null() {
            return Err(E_POINTER.into());
        }
        let object = unsafe { IInspectable::from_raw(raw) };
        if ty == "Windows.UI.Xaml.Hosting.DesktopWindowXamlSource" {
            let (root, hwnd) = host_info(&object)?;
            if matches!(
                window_class(hwnd).as_str(),
                "Shell_TrayWnd" | "Shell_SecondaryTrayWnd" | "TopLevelWindowForOverflowXamlIsland"
            ) {
                UI.with(|cell| {
                    if let Ok(mut ui) = cell.try_borrow_mut() {
                        ui.roots.insert(root, hwnd);
                    }
                });
            }
            return Ok(());
        }
        let f = object.cast::<FrameworkElement>()?;
        let root = f.XamlRoot()?.as_raw() as usize;
        let hwnd = UI.with(|cell| {
            cell.try_borrow()
                .ok()
                .and_then(|u| u.roots.get(&root).cloned())
        });
        if let Some(hwnd) = hwnd {
            if ty == "SystemTray.NotificationAreaOverflow" {
                UI.with(|cell| {
                    if let Ok(mut ui) = cell.try_borrow_mut() {
                        ui.overflow = Some(f);
                    }
                });
                return Ok(());
            }
            let area = f.cast::<ItemsControl>()?;
            if ty == "SystemTray.NotificationAreaIcons" && window_class(hwnd) == "Shell_TrayWnd" {
                let disp = AgileReference::new(&f.Dispatcher()?)?;
                if let Ok(mut lock) = self.dispatcher.lock() {
                    *lock = Some(disp);
                }
            }
            let name = f.Name()?.to_string_lossy();
            UI.with(|cell| {
                if let Ok(mut ui) = cell.try_borrow_mut() {
                    if name == "NotificationAreaIcons" {
                        ui.areas.insert(hwnd, area);
                    } else if name == "ControlCenterButton" {
                        ui.quick.insert(hwnd, area);
                    }
                }
            });
        }
        Ok(())
    }
}
// Only read or write XAML controls on their owning dispatcher. The pipe
// worker may wait for the UI, but the taskbar thread never waits for DMT.
fn dispatch<F: Fn(&mut Ui) -> Result<()> + Send + 'static>(
    dispatcher: &Dispatcher,
    f: F,
) -> Result<()> {
    let d = dispatcher
        .lock()
        .ok()
        .and_then(|g| g.clone())
        .ok_or(Error::from(E_POINTER))?
        .resolve()?;
    let (tx, rx) = std::sync::mpsc::sync_channel(1);
    let handler = DispatchedHandler::new(move || {
        let worked = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
            UI.with(|cell| f(&mut cell.borrow_mut()))
        }))
        .unwrap_or(Err(E_POINTER.into()));
        let _ = tx.send(worked);
        Ok(())
    });
    let _action = d.RunAsync(CoreDispatcherPriority::Normal, &handler)?;
    rx.recv_timeout(std::time::Duration::from_secs(3))
        .unwrap_or(Err(E_POINTER.into()))
}
fn observe(site: AgileReference<IUnknown>) -> Result<()> {
    let obj = site.resolve()?;
    let tree = obj.cast::<ITreeService>()?;
    let diag = AgileReference::new(&obj.cast::<IDiagnostics>()?)?;
    let dispatcher = Dispatcher::default();
    let watcher: ITreeCallback2 = Watch {
        diag,
        dispatcher: dispatcher.clone(),
    }
    .into();
    let listener = watcher.cast::<ITreeCallback>()?;
    let pipe = std::fs::OpenOptions::new()
        .read(true)
        .write(true)
        .security_qos_flags(0x10000) // SECURITY_IDENTIFICATION
        .open(format!(r"\\.\pipe\Dmt.NativeTray.{}", std::process::id()))
        .map_err(|_| Error::from(E_POINTER))?;
    unsafe {
        tree.AdviseVisualTreeChange(listener.as_raw()).ok()?;
    }

    let result = run(&dispatcher, pipe);
    let detach = unsafe { tree.UnadviseVisualTreeChange(listener.as_raw()).ok() };
    let _ = dispatch(&dispatcher, |ui| {
        ui.restore();
        *ui = Ui::default();
        Ok(())
    });

    detach.and(result)
}

// DllCanUnloadNow keeps this guard alive for the lifetime of the shell.
// Even a failed attempt must not cause another root enumeration.
fn claim_diagnostics_session() -> bool {
    use std::sync::atomic::{AtomicBool, Ordering};
    static ATTACHED: AtomicBool = AtomicBool::new(false);
    !ATTACHED.swap(true, Ordering::AcqRel)
}

#[implement(IObjectWithSite)]
struct TraySite;
impl IObjectWithSite_Impl for TraySite_Impl {
    fn SetSite(&self, site: Ref<IUnknown>) -> Result<()> {
        if let Some(site) = site.as_ref() {
            // Never register a second diagnostics listener in this shell process.
            if !claim_diagnostics_session() {
                return Err(E_NOINTERFACE.into());
            }
            let site = AgileReference::new(site)?;
            let _ = std::thread::Builder::new().spawn(move || {
                if unsafe { CoInitializeEx(None, COINIT_MULTITHREADED) }.is_ok() {
                    let _ = observe(site);
                    unsafe {
                        CoUninitialize();
                    }
                }
            });
        }
        Ok(())
    }
    fn GetSite(&self, _: *const GUID, out: *mut *mut c_void) -> Result<()> {
        if !out.is_null() {
            unsafe { *out = std::ptr::null_mut() };
        }
        Err(E_NOINTERFACE.into())
    }
}
#[implement(IClassFactory)]
struct Factory;
impl IClassFactory_Impl for Factory_Impl {
    fn CreateInstance(
        &self,
        outer: Ref<IUnknown>,
        iid: *const GUID,
        out: *mut *mut c_void,
    ) -> Result<()> {
        if outer.as_ref().is_some() {
            return Err(CLASS_E_NOAGGREGATION.into());
        }
        let instance: IObjectWithSite = TraySite.into();
        unsafe { instance.query(iid, out).ok() }
    }
    fn LockServer(&self, _: BOOL) -> Result<()> {
        Ok(())
    }
}
/// COM entry point for the DMT tray diagnostics site.
///
/// # Safety
/// COM must supply readable class and interface IDs and a writable output pointer.
#[no_mangle]
pub unsafe extern "system" fn DllGetClassObject(
    id: *const GUID,
    iid: *const GUID,
    out: *mut *mut c_void,
) -> HRESULT {
    if id.is_null() || iid.is_null() || out.is_null() {
        return E_POINTER;
    }
    *out = std::ptr::null_mut();
    if *id != CLASS {
        return CLASS_E_CLASSNOTAVAILABLE;
    }
    let factory: IClassFactory = Factory.into();
    factory.query(iid, out)
}
#[no_mangle]
pub extern "system" fn DllCanUnloadNow() -> HRESULT {
    S_FALSE
}

use std::io::{BufRead, BufReader, Read};
use std::os::windows::fs::OpenOptionsExt;
use windows_collections::IVectorView;

// Keep the original observable sources, including the empty secondary lists.
// A view only borrows icon models. It never edits Explorer's actual collection.
struct Entry {
    model: IInspectable,
    promoted: bool,
}
struct Saved {
    control: ItemsControl,
    source: IInspectable,
    visibility: Visibility,
    projection: Option<ItemsControl>,
}

impl Saved {
    // Keep a private, observable list for each secondary. Replace only the
    // changed models so XAML never unloads an unrelated notification button.
    fn update_secondary(&mut self, selected: &[IInspectable]) -> Result<()> {
        if self.projection.is_none() {
            self.projection = Some(ItemsControl::new()?);
        }
        let list = self.projection.as_ref().unwrap().Items()?;
        let mut current = (0..list.Size()?)
            .map(|i| list.GetAt(i))
            .collect::<Result<Vec<_>>>()?;
        if current != selected {
            for i in (0..current.len()).rev() {
                if !selected.contains(&current[i]) {
                    list.RemoveAt(i as u32)?;
                    current.remove(i);
                }
            }
            for (i, model) in selected.iter().enumerate() {
                if current.get(i) == Some(model) {
                    continue;
                }
                if let Some(old) = current.iter().position(|m| m == model) {
                    list.RemoveAt(old as u32)?;
                    current.remove(old);
                }
                list.InsertAt(i as u32, model)?;
                current.insert(i, model.clone());
            }
        }
        if self.control.ItemsSource().ok() != Some(list.cast::<IInspectable>()?) {
            self.control.SetItemsSource(&list)?;
        }
        Ok(())
    }
}

impl Ui {
    fn restore(&mut self) {
        self.layouts.clear();
        self.restore_tray();
    }
    fn restore_tray(&mut self) {
        for saved in self.saved.drain(..).rev() {
            let _ = saved.control.SetItemsSource(&saved.source);
            let _ = saved.control.SetVisibility(saved.visibility);
            let _ = saved.control.UpdateLayout();
        }
        self.entries.clear();
    }
    fn snapshot(&mut self, include_tray: bool) -> Result<String> {
        // Keep secondary taskbars and quick settings mounted during discovery.
        // Only disabling tray customization should restore every original list.
        if !include_tray {
            self.restore_tray();
        }
        self.entries.clear();
        self.areas
            .retain(|h, c| !window_class(*h).is_empty() && c.IsLoaded().unwrap_or(false));
        let mut rows = String::new();
        let main = self
            .areas
            .iter()
            .find(|(h, _)| window_class(**h) == "Shell_TrayWnd")
            .map(|(_, area)| area)
            .ok_or(Error::from(E_POINTER))?;
        // Read the primary's original models and put its filtered view back
        // within this dispatcher turn, before the pipe round trip.
        let filtered = if let Some(saved) = self.saved.iter().find(|s| s.control == *main) {
            let current = main.ItemsSource()?;
            if current != saved.source {
                main.SetItemsSource(&saved.source)?;
                Some(current)
            } else {
                None
            }
        } else {
            None
        };
        main.UpdateLayout()?;
        let icons = include_tray
            .then(|| icon_views(main))
            .into_iter()
            .flatten()
            .map(|v| (v, true))
            .chain(
                self.overflow
                    .iter()
                    .flat_map(icon_views)
                    .map(|v| (v, false)),
            );
        for (icon, promoted) in icons.take(if include_tray { 512 } else { 0 }) {
            let Ok(model) = icon.DataContext() else {
                continue;
            };
            let label = Props::GetName(&icon).unwrap_or_default().to_string_lossy();
            let label: String = label
                .chars()
                .take(180)
                .map(|c| if c.is_control() { ' ' } else { c })
                .collect();
            if self.entries.iter().any(|old| old.model == model) {
                continue;
            }
            rows.push_str(if promoted { "P\t" } else { "H\t" });
            rows.push_str(&label);
            rows.push('\n');
            self.entries.push(Entry { model, promoted });
        }
        if let Some(source) = filtered {
            main.SetItemsSource(&source)?;
            main.UpdateLayout()?;
        }
        for h in self.areas.keys() {
            rows.push_str(&format!("B\t{h}\n"));
        }
        Ok(rows)
    }

    fn save(&mut self, c: &ItemsControl) -> Result<()> {
        if !self.saved.iter().any(|s| s.control == *c) {
            self.saved.push(Saved {
                control: c.clone(),
                source: c.ItemsSource()?,
                visibility: c.Visibility()?,
                projection: None,
            });
        }
        Ok(())
    }

    fn apply(&mut self, rules: &[Panel]) -> Result<bool> {
        let primary = self
            .areas
            .keys()
            .find(|h| window_class(**h) == "Shell_TrayWnd")
            .copied()
            .ok_or(Error::from(E_POINTER))?;
        let quick_source = self.quick.get(&primary).and_then(|c| {
            self.saved
                .iter()
                .find(|s| s.control == *c)
                .map(|s| s.source.clone())
                .or_else(|| c.ItemsSource().ok())
        });
        let mut applied = 0;
        let mut complete = true;
        self.layouts.retain(|h, layout| {
            rules
                .iter()
                .any(|r| r.window == *h && r.size == Some(layout.size))
                && self.areas.get(h).is_some_and(|area| layout.owns(area))
        });
        for rule in rules {
            let Some(c) = self.areas.get(&rule.window).cloned() else {
                continue;
            };
            let is_primary = primary == rule.window;
            if !is_primary && window_class(rule.window) != "Shell_SecondaryTrayWnd" {
                continue;
            }
            if rule.icons.len() != self.entries.len() {
                continue;
            }
            if !rule.tray {
                applied += 1;
                continue;
            }
            let original = self
                .entries
                .iter()
                .zip(&rule.icons)
                .all(|(e, show)| *show == (is_primary && e.promoted));
            let prior = self
                .saved
                .iter()
                .find(|s| s.control == c)
                .map(|s| s.source.clone());
            if !original {
                let selected: Vec<_> = self
                    .entries
                    .iter()
                    .zip(&rule.icons)
                    .filter(|(_, show)| **show)
                    .map(|(item, _)| item.model.clone())
                    .collect();
                self.save(&c)?;
                if is_primary {
                    let selected: Vec<_> = selected.into_iter().map(Some).collect();
                    if !same_view(&c.ItemsSource()?, &selected) {
                        c.SetItemsSource(&IVectorView::<IInspectable>::from(selected))?;
                    }
                } else {
                    self.saved
                        .iter_mut()
                        .find(|s| s.control == c)
                        .ok_or(Error::from(E_POINTER))?
                        .update_secondary(&selected)?;
                }
            } else if let Some(prior) = prior {
                if c.ItemsSource()? != prior {
                    c.SetItemsSource(&prior)?;
                }
                if let Some(saved) = self.saved.iter_mut().find(|s| s.control == c) {
                    saved.projection = None;
                }
            }
            if let Some(quick) = self.quick.get(&rule.window).cloned() {
                if let Some(source) = quick_source.as_ref() {
                    let wanted = if rule.quick {
                        Visibility::Visible
                    } else {
                        Visibility::Collapsed
                    };
                    if quick.Visibility()? != wanted {
                        self.save(&quick)?;
                        if !is_primary && rule.quick {
                            quick.SetItemsSource(source)?;
                        }
                        quick.SetVisibility(wanted)?;
                    }
                }
            }
            c.UpdateLayout()?;
            applied += 1;
        }
        if applied == 0 {
            return Err(E_POINTER.into());
        }
        for rule in rules {
            let Some(size) = rule.size else { continue };
            let Some(area) = self.areas.get(&rule.window) else {
                continue;
            };
            if let std::collections::hash_map::Entry::Vacant(slot) = self.layouts.entry(rule.window)
            {
                match sizing::Layout::new(rule.window, area, size) {
                    Ok(layout) => {
                        slot.insert(layout);
                    }
                    Err(_) => {
                        complete = false;
                        continue;
                    }
                }
            }
            if let Some(layout) = self.layouts.get_mut(&rule.window) {
                complete &= layout.update().unwrap_or(false);
            }
        }
        Ok(complete && applied == rules.len())
    }
}

fn same_view(source: &IInspectable, expected: &[Option<IInspectable>]) -> bool {
    let Ok(items) = source.cast::<IVectorView<IInspectable>>() else {
        return false;
    };
    items.Size().ok() == Some(expected.len() as u32)
        && expected.iter().enumerate().all(|(i, model)| {
            model.is_some() && items.GetAt(i as u32).ok().as_ref() == model.as_ref()
        })
}

struct Panel {
    window: usize,
    tray: bool,
    size: Option<sizing::Size>,
    quick: bool,
    icons: Vec<bool>,
}
impl Panel {
    fn parse(field: &str) -> Option<Self> {
        let mut fields = field.split(':');
        let window = fields.next()?.parse().ok()?;
        let flag = fields.next()?;
        let quick = match flag {
            "-" => false,
            "0" => false,
            "1" => true,
            _ => return None,
        };
        let bits = fields.next()?;
        let size = match fields.next() {
            Some(value) => Some(sizing::Size::parse(value)?),
            None => None,
        };
        if bits.len() > 512
            || (flag == "-" && !bits.is_empty())
            || !bits.bytes().all(|b| b == b'0' || b == b'1')
            || fields.next().is_some()
        {
            return None;
        }
        Some(Self {
            window,
            size,
            tray: flag != "-",
            quick,
            icons: bits.bytes().map(|b| b == b'1').collect(),
        })
    }
}

// A local DMT session only sends taskbar handles, visibility bits and bounded dimensions. No paths,
// executable commands or property names are accepted from the pipe.
fn run(d: &Dispatcher, pipe: std::fs::File) -> Result<()> {
    let mut reader = BufReader::new(pipe);
    loop {
        let mut msg = String::new();
        let read = Read::by_ref(&mut reader).take(65536).read_line(&mut msg);
        if !msg.ends_with('\n') || !matches!(read, Ok(1..)) {
            break;
        }
        let line = msg.trim_end_matches(['\r', '\n']);
        if line == "reset" {
            dispatch(d, |ui| {
                ui.restore();
                Ok(())
            })?;
            if writeln!(reader.get_mut(), "ok").is_err() {
                break;
            }
        } else if line == "scan" || line == "bars" {
            let include_tray = line == "scan";
            let (tx, rx) = std::sync::mpsc::channel();
            dispatch(d, move |ui| {
                let _ = tx.send(ui.snapshot(include_tray)?);
                Ok(())
            })?;
            let Ok(rows) = rx.recv() else {
                break;
            };
            if writeln!(reader.get_mut(), "{rows}.").is_err() {
                break;
            }
        } else if let Some(data) = line.strip_prefix("apply ") {
            let Some(panels) = data
                .split(',')
                .take(64)
                .map(Panel::parse)
                .collect::<Option<Vec<_>>>()
            else {
                break;
            };
            let (tx, rx) = std::sync::mpsc::channel();
            dispatch(d, move |ui| {
                let _ = tx.send(ui.apply(&panels)?);
                Ok(())
            })?;
            let response = if rx.recv() == Ok(true) {
                "ok"
            } else {
                "partial"
            };
            if writeln!(reader.get_mut(), "{response}").is_err() {
                break;
            }
        } else {
            break;
        }
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::Panel;

    #[test]
    fn refresh_preserves_the_view_until_a_model_changes() {
        use super::{same_view, IInspectable, IVectorView, Interface};
        let model = || {
            IVectorView::<IInspectable>::from(Vec::new())
                .cast::<IInspectable>()
                .unwrap()
        };
        let first = Some(model());
        let second = Some(model());
        let icons = vec![first.clone(), second.clone()];
        let view = IVectorView::<IInspectable>::from(icons.clone())
            .cast::<IInspectable>()
            .unwrap();
        assert!(same_view(&view, &icons));
        assert!(!same_view(&view, &[second.clone(), first.clone()]));
        assert!(!same_view(&view, &[first.clone(), Some(model())]));
        assert!(!same_view(&view, &[first]));
    }

    #[test]
    fn the_same_shell_can_never_claim_diagnostics_twice() {
        assert!(super::claim_diagnostics_session());
        for _ in 0..100 {
            assert!(!super::claim_diagnostics_session());
        }
    }

    #[test]
    fn native_masks_preserve_the_order_of_icons() {
        let panel = Panel::parse("379:1:0101").unwrap();
        assert_eq!(panel.window, 379);
        assert!(panel.quick);
        assert_eq!(panel.icons, [false, true, false, true]);
    }

    #[test]
    fn empty_tray_can_still_show_quick_settings() {
        let panel = Panel::parse("32:1:").unwrap();
        assert!(panel.icons.is_empty() && panel.quick);
    }

    #[test]
    fn reject_invalid_or_oversized_messages() {
        for value in ["", "-42:0:1", "23:2:001", "21:1:0:0", "5:0:21", "7:1"] {
            assert!(Panel::parse(value).is_none());
        }
        assert!(Panel::parse(&format!("2:1:{}", "1".repeat(513))).is_none());
    }
}
