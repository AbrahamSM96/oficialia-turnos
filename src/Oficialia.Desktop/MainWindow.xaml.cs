using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Oficialia.Desktop;

// No app logic: the window only hosts MainViewModel.Current. The code below is a pure view
// concern: it asks Windows to draw the title bar dark or light, to match the theme.
public partial class MainWindow : Window
{
    // DWMWA_USE_IMMERSIVE_DARK_MODE, supported since Windows 10 version 2004.
    private const int UseImmersiveDarkMode = 20;

    private bool _darkTitleBar;

    public MainWindow() => InitializeComponent();

    public void SetDarkTitleBar(bool dark)
    {
        _darkTitleBar = dark;
        var window = new WindowInteropHelper(this).Handle;
        if (window != IntPtr.Zero)
        {
            ApplyTitleBar(window);
        }
    }

    // Runs once the native window exists, just before it is shown.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyTitleBar(new WindowInteropHelper(this).Handle);
    }

    private void ApplyTitleBar(IntPtr window)
    {
        var enabled = _darkTitleBar ? 1 : 0;
        // Older Windows versions return an error code and keep the light bar: safe to ignore.
        _ = DwmSetWindowAttribute(window, UseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    // A function of Windows itself (dwmapi.dll), not of .NET.
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
