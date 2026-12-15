using Velopack;

namespace Oficialia.Desktop;

// Real entry point of Oficialia.exe (set as StartupObject in the .csproj).
public static class Program
{
    // [STAThread]: WPF windows must run on a "single-threaded apartment" thread.
    [STAThread]
    public static void Main()
    {
        // Must be the FIRST line. While installing, updating or uninstalling, Velopack starts
        // this exe with special arguments; Run() handles them and exits before any window.
        // On a normal start it also installs an update downloaded in the previous session
        // (that is how "se instalará la próxima vez que abras el programa" works).
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();   // loads App.xaml (resources)
        app.Run();
    }
}
