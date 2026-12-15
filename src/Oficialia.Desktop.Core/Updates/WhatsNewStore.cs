namespace Oficialia.Desktop.Core.Updates;

// Remembers release notes between "downloaded" and "first run of the new version", so the
// "Novedades" panel appears once after each update and never again.
// Files, in a per-user folder (survives updates and reinstalls):
//   notes-<version>.md   notes saved when that version was downloaded
//   last-seen.txt        last version whose notes were already shown (or skipped)
public sealed class WhatsNewStore(string folder)
{
    private string LastSeenFile => Path.Combine(folder, "last-seen.txt");

    private string NotesFile(string version) => Path.Combine(folder, $"notes-{version}.md");

    public void SaveNotes(string version, string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return;
        }

        Try(() =>
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(NotesFile(version), markdown);
        });
    }

    // Notes of currentVersion if they were not shown yet; marks them as shown.
    // A fresh install (no last-seen yet) shows nothing: there is nothing "new" to tell.
    public string? TakeUnseen(string currentVersion)
    {
        string? notes = null;
        Try(() =>
        {
            var lastSeen = File.Exists(LastSeenFile) ? File.ReadAllText(LastSeenFile).Trim() : null;
            if (lastSeen == currentVersion)
            {
                return;
            }

            var notesFile = NotesFile(currentVersion);
            if (lastSeen is not null && File.Exists(notesFile))
            {
                notes = File.ReadAllText(notesFile);
            }

            // Clean up: notes of this and older versions are no longer needed.
            foreach (var old in Directory.Exists(folder) ? Directory.GetFiles(folder, "notes-*.md") : [])
            {
                if (old != notesFile)
                {
                    File.Delete(old);
                }
            }

            Directory.CreateDirectory(folder);
            File.WriteAllText(LastSeenFile, currentVersion);
            File.Delete(notesFile);
        });
        return notes;
    }

    // "What's new" is a courtesy: a disk problem here must never stop the app.
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
