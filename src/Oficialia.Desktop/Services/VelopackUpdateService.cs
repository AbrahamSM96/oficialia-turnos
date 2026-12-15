using System.IO;
using System.Reflection;
using Oficialia.Desktop.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace Oficialia.Desktop.Services;

// Updates with Velopack, reading the public GitHub Releases of the repository (user
// decision: the repo and its installers are public; they contain no data or passwords).
// Strategy pattern: ViewModels only know IUpdateService.
//
// Installed copies live in %LocalAppData%\OficialiaPartes (per Windows user, no admin
// rights). User data stays in %LocalAppData%\Oficialia, a DIFFERENT folder, so
// uninstalling or updating never deletes the theme choice, logs or these notes.
public sealed class VelopackUpdateService : IUpdateService
{
    private readonly UpdateManager _manager;
    private readonly WhatsNewStore _whatsNew;
    private UpdateInfo? _downloaded;

    public VelopackUpdateService(AppSettings settings)
    {
        // null token = anonymous access (public repository); false = ignore pre-releases.
        _manager = new UpdateManager(new GithubSource(settings.UpdatesRepositoryUrl, null, false));
        _whatsNew = new WhatsNewStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Oficialia", "updates"));
    }

    // From Velopack when installed; from the assembly when running from Visual Studio.
    public string CurrentVersion =>
        _manager.CurrentVersion?.ToString()
        ?? Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "dev";

    public async Task<AvailableUpdate?> CheckAndDownloadAsync(CancellationToken ct)
    {
        // Started with dotnet run / Visual Studio: there is no installation to update.
        if (!_manager.IsInstalled)
        {
            return null;
        }

        if (_downloaded is null)
        {
            var info = await _manager.CheckForUpdatesAsync();
            if (info is null)
            {
                return null;
            }

            // Downloads only the differences when possible (small delta packages).
            await _manager.DownloadUpdatesAsync(info, null, ct);
            _whatsNew.SaveNotes(info.TargetFullRelease.Version.ToString(), info.TargetFullRelease.NotesMarkdown);
            _downloaded = info;
        }

        return new AvailableUpdate(_downloaded.TargetFullRelease.Version.ToString());
    }

    public void RestartToApply()
    {
        if (_downloaded is not null)
        {
            // Closes this process, installs, and starts the new version.
            _manager.ApplyUpdatesAndRestart(_downloaded.TargetFullRelease);
        }
    }

    public string? TakeWhatsNew() => _manager.IsInstalled ? _whatsNew.TakeUnseen(CurrentVersion) : null;
}
