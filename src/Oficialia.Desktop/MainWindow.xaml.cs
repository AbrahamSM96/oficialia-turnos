using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Oficialia.Desktop;

// No app logic: the window only hosts MainViewModel.Current. The code below is a pure view
// concern: it asks Windows to draw the title bar dark, to match the rest of the app.
public partial class MainWindow : Window
{
    // DWMWA_USE_IMMERSIVE_DARK_MODE, supported since Windows 10 version 2004.
    private const int UseImmersiveDarkMode = 20;

    public MainWindow() => InitializeComponent();

    // Runs once the native window exists, just before it is shown.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var enabled = 1;
        // Older Windows versions return an error code and keep the light bar: safe to ignore.
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    // A function of Windows itself (dwmapi.dll), not of .NET.
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
