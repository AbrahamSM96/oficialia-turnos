using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Core.Updates;

// State of the two update notices at the top of the main screen and the version shown in
// the sidebar. Singleton: it lives for the whole run (an update found before login is
// still announced after it), unlike the shell, which is rebuilt on every login.
//
// Update flow, without interrupting anyone:
//   1. at start and every few hours: look for a new release, download it silently
//   2. notice "Hay una versión nueva lista" + "Reiniciar ahora" (optional)
//   3. if ignored, it installs by itself the next time the program opens
//   4. first run of the new version: "Novedades" panel with the release notes
public sealed partial class UpdatesViewModel(IUpdateService updates) : ObservableObject
{
    // Shown in the sidebar: helps support ("¿qué versión tienes?").
    public string CurrentVersionText => string.Format(UiText.VersionLabel, updates.CurrentVersion);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReadyUpdate), nameof(ReadyUpdateText))]
    private AvailableUpdate? _readyUpdate;

    public bool HasReadyUpdate => ReadyUpdate is not null;

    public string ReadyUpdateText => ReadyUpdate is null ? "" : string.Format(UiText.UpdateReady, ReadyUpdate.Version);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWhatsNew))]
    private string? _whatsNew;

    public bool HasWhatsNew => WhatsNew is not null;

    public string WhatsNewTitle => string.Format(UiText.WhatsNewTitle, updates.CurrentVersion);

    // Set by the shell: false while a form has unsaved changes and the person chose to stay.
    public Func<bool>? CanRestart { get; set; }

    // Call once at startup: shows the notes if this is the first run after an update.
    public void ShowWhatsNewIfUpdated()
    {
        var notes = updates.TakeWhatsNew();
        WhatsNew = notes is null ? null : ReleaseNotesText.ToPlain(notes);
    }

    public async Task CheckAsync(CancellationToken ct)
    {
        if (ReadyUpdate is not null)
        {
            return; // already downloaded; nothing else to do until restart
        }

        try
        {
            ReadyUpdate = await updates.CheckAndDownloadAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No internet, GitHub down... Updates are never worth bothering the user:
            // the next check will try again.
        }
    }

    // Checks now and then every "interval" until the app closes (ct cancelled).
    // The offices keep the program open all day, so a single check at start is not enough.
    public async Task RunPeriodicChecksAsync(TimeSpan interval, TimeProvider time, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await CheckAsync(ct);
                await Task.Delay(interval, time, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // App closing.
        }
    }

    [RelayCommand]
    private void RestartNow()
    {
        if (ReadyUpdate is not null && (CanRestart?.Invoke() ?? true))
        {
            updates.RestartToApply();
        }
    }

    [RelayCommand]
    private void DismissWhatsNew() => WhatsNew = null;
}
