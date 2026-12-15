namespace Oficialia.Desktop.Core.Updates;

// A newer version that is already downloaded and ready to install.
public sealed record AvailableUpdate(string Version);

// Automatic updates of the desktop client. The real implementation (Velopack, reading the
// GitHub Releases of the repository) lives in Oficialia.Desktop; ViewModels only see this
// interface, so tests can pretend an update exists.
public interface IUpdateService
{
    // Version running now, e.g. "1.3.0" ("dev" when started from Visual Studio / dotnet run).
    string CurrentVersion { get; }

    // Looks for a newer release and downloads it in the background.
    // null = already up to date, or updates are not possible (development build, no network).
    // A downloaded update installs by itself the next time the app starts.
    Task<AvailableUpdate?> CheckAndDownloadAsync(CancellationToken ct);

    // Closes the app, installs the downloaded update and opens the new version.
    void RestartToApply();

    // Release notes of the version now running, only the first time it runs after an
    // update (null otherwise). Markdown, as written in CHANGELOG.md.
    string? TakeWhatsNew();
}
