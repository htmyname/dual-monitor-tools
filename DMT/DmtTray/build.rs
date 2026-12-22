fn main() {
    let path = std::path::PathBuf::from(std::env::var_os("SystemRoot").unwrap())
        .join(r"System32\WinMetadata\Windows.UI.Xaml.winmd");
    let output = std::path::PathBuf::from(std::env::var_os("OUT_DIR").unwrap()).join("xaml.rs");
    println!("cargo:rerun-if-changed=build.rs");
    let args = [
        "--in",
        "default",
        path.to_str().unwrap(),
        "--out",
        output.to_str().unwrap(),
        "--no-allow",
        "--filter",
        "Windows.UI.Xaml.FrameworkElement",
        "Windows.UI.Xaml.Controls.ItemsControl",
        "Windows.UI.Xaml.Media.VisualTreeHelper",
        "Windows.UI.Xaml.Automation.AutomationProperties",
        "Windows.UI.Xaml.Hosting.DesktopWindowXamlSource",
        "Windows.UI.Xaml.Visibility",
        "Windows.UI.Xaml.DependencyObject",
        "Windows.UI.Xaml.UIElement",
        "Windows.UI.Xaml.DependencyProperty",
        "Windows.UI.Xaml.XamlRoot",
        "Windows.UI.Xaml.Media.GeneralTransform",
        "Windows.UI.Xaml.Media.ScaleTransform",
        "Windows.UI.Xaml.Media.Transform",
        "Windows.UI.Xaml.Thickness",
        "Windows.UI.Xaml.VerticalAlignment",
        "Windows.UI.Xaml.DependencyPropertyChangedCallback",
        "Windows.UI.Xaml.Controls.Grid",
        "Windows.UI.Xaml.Controls.Panel",
        "Windows.UI.Xaml.Hosting.WindowsXamlManager",
        "Windows.UI.Xaml.Controls.Control",
        "Windows.UI.Xaml.Controls.ContentControl",
        "Windows.Foundation.Point",
        "Windows.UI.Core.CoreDispatcher",
        "Windows.UI.Core.CoreDispatcherPriority",
        "Windows.UI.Core.DispatchedHandler",
        "Windows.Foundation.IAsyncAction",
        "--no-toml",
    ];
    let _ = windows_bindgen::bindgen(args);
}
