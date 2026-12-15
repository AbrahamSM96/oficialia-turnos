using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels;
using Oficialia.Desktop.Behaviors;
using Oficialia.Desktop.Core.ViewModels.Forms;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Desktop.Core.Updates;
using Oficialia.Desktop.Services;

namespace Oficialia.Desktop;

// Composition root: the one place where the app's objects are created and connected.
// Runs when Oficialia.exe starts.
public partial class App : Application
{
    private ServiceProvider? _services;

    // Stops the background update checks when the program closes.
    private readonly CancellationTokenSource _closing = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Any unexpected error shows a friendly message instead of closing the app.
        DispatcherUnhandledException += OnUnhandledException;

        // WPF formats dates and numbers as en-US unless told otherwise. This makes every
        // window use Mexican Spanish: 14/12/2026, calendar months in Spanish.
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("es-MX")));

        ComboBoxWheelGuard.Register();
        // In the background: it must not delay the first window.
        _ = Task.Run(PdfService.CleanTemporaryFiles);

        var settings = AppSettings.Load(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        _services = ConfigureServices(settings).BuildServiceProvider();

        var main = _services.GetRequiredService<MainViewModel>();
        var theme = _services.GetRequiredService<ThemeService>();
        theme.Restore();
        var window = new MainWindow { DataContext = main };
        window.SourceInitialized += (_, _) => TitleBar.SetDark(window, theme.IsDark);
        theme.Changed += dark => TitleBar.SetDark(window, dark);
        // Closing the window also asks before losing unsaved changes.
        window.Closing += (_, args) => args.Cancel = !main.CanClose();
        main.Start();
        window.Show();

        // Updates: "Novedades" after an update, then silent checks in the background
        // (now and every few hours; the offices keep the program open all day).
        var updates = _services.GetRequiredService<UpdatesViewModel>();
        updates.ShowWhatsNewIfUpdated();
        _ = updates.RunPeriodicChecksAsync(
            TimeSpan.FromHours(settings.UpdateCheckIntervalHours), TimeProvider.System, _closing.Token);
    }

    // Dependency injection: Singleton = one shared instance; Transient = a new one each
    // time (every screen opening gets a fresh ViewModel).
    private static ServiceCollection ConfigureServices(AppSettings settings)
    {
        var services = new ServiceCollection();

        // Singletons (CLAUDE.md: ApiClient, SessionContext, CatalogCache).
        services.AddSingleton(settings);
        services.AddSingleton(new HttpClient
        {
            BaseAddress = new Uri(settings.ApiBaseUrl),
            Timeout = TimeSpan.FromSeconds(settings.RequestTimeoutSeconds),
        });
        services.AddSingleton<SessionContext>();
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
        services.AddSingleton<IApiClient, ApiClient>();
        services.AddSingleton<CatalogCache>();
        services.AddSingleton<IViewModelFactory, ServiceProviderViewModelFactory>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(s => s.GetRequiredService<ThemeService>());
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IPdfService, PdfService>();
        services.AddSingleton(new YearMottos(settings.YearMottos));
        services.AddSingleton<VolanteBuilder>();
        services.AddSingleton<IVolanteService, VolanteService>();
        services.AddSingleton<MainViewModel>();

        // Automatic updates from GitHub Releases (Strategy: Velopack behind IUpdateService).
        services.AddSingleton<IUpdateService, VelopackUpdateService>();
        services.AddSingleton<UpdatesViewModel>();

        // Screens.
        services.AddTransient<LoginViewModel>();
        services.AddTransient<ChangePasswordViewModel>();
        services.AddTransient<ShellViewModel>();
        services.AddTransient<DashboardPageViewModel>();
        services.AddTransient<DocumentsPageViewModel>();
        services.AddTransient<DocumentFormViewModel>();
        services.AddTransient<CatalogsPageViewModel>();
        services.AddTransient<UsersPageViewModel>();

        return services;
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Details go to a log file for the developer; the user sees a short message.
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Oficialia", "logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, $"error-{DateTime.Now:yyyyMMdd}.log"), $"{DateTime.Now:O}\n{e.Exception}\n\n");
        }
        catch (IOException)
        {
            // Logging must never crash the app.
        }

        MessageBox.Show((string)FindResource("Error.Unexpected"), (string)FindResource("Error.Title"),
            MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _closing.Cancel();
        _services?.Dispose();
        base.OnExit(e);
    }
}
