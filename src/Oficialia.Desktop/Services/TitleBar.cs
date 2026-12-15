using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Oficialia.Desktop.Services;

// Windows draws the title bar, so resources cannot color it: this asks for its dark or
// light version, to match the theme.
public static class TitleBar
{
    // DWMWA_USE_IMMERSIVE_DARK_MODE, supported since Windows 10 version 2004.
    private const int UseImmersiveDarkMode = 20;

    // Call once the native window exists (SourceInitialized) or later.
    public static void SetDark(Window window, bool dark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var enabled = dark ? 1 : 0;
        // Older Windows versions return an error code and keep the light bar: safe to ignore.
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    // A function of Windows itself (dwmapi.dll), not of .NET.
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
