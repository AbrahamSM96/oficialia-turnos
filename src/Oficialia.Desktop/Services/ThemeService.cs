using System.IO;
using System.Windows;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Services;

// Light/dark mode. The colors are in Themes/Light.xaml and Themes/Dark.xaml, which define
// the same keys; switching = replacing one dictionary with the other. Views refresh by
// themselves because they read colors with DynamicResource.
// The choice is saved per Windows user: each person keeps their own.
public sealed class ThemeService : IThemeService
{
    private static readonly string SettingFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Oficialia", "theme.txt");

    public bool IsDark { get; private set; }

    // For the window's title bar, which Windows draws and resources cannot reach.
    public event Action<bool>? Changed;

    // Call at startup, before creating the window. Light unless dark was chosen before.
    public void Restore()
    {
        try
        {
            if (File.Exists(SettingFile) && File.ReadAllText(SettingFile).Trim() == "dark")
            {
                Apply(true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Unreadable setting: keep the light theme.
        }
    }

    public void SetDark(bool dark)
    {
        Apply(dark);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingFile)!);
            File.WriteAllText(SettingFile, dark ? "dark" : "light");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not saved: the theme still changes, only for this session.
        }
    }

    private void Apply(bool dark)
    {
        IsDark = dark;
        // App.xaml merges the color dictionary first (index 0).
        Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };
        Changed?.Invoke(dark);
    }
}
