using System.Windows;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Pages;

namespace Oficialia.Desktop.Services;

// Opens the slip preview on top of the main window.
public sealed class VolanteService(ThemeService theme) : IVolanteService
{
    public void Show(Volante volante)
    {
        var window = new VolanteWindow { DataContext = volante, Owner = Application.Current.MainWindow };
        window.SourceInitialized += (_, _) => TitleBar.SetDark(window, theme.IsDark);
        window.ShowDialog();
    }
}
