using System.IO;
using System.Text.Json;

namespace Oficialia.Desktop;

// Client settings. Read from two files, the second one winning:
//   1. appsettings.json next to Oficialia.exe: shipped with every release. The release
//      workflow writes the production API address into it, so a new PC works right after
//      installing. Updates REPLACE this file: never edit it on a PC.
//   2. %ProgramData%\Oficialia\appsettings.json (optional): IT's per-PC override, e.g.
//      a test PC pointing to another server. Updates never touch it.
public sealed class AppSettings
{
    // Address of the API, e.g. http://192.168.112.10:5102/ (must end with "/").
    public string ApiBaseUrl { get; set; } = "http://localhost:5102/";

    public int RequestTimeoutSeconds { get; set; } = 30;

    // Official phrase printed on the slips of each year.
    public Dictionary<string, string> YearMottos { get; set; } = [];

    // GitHub repository whose Releases contain the updates.
    public string UpdatesRepositoryUrl { get; set; } = "https://github.com/AbrahamSM96/oficialia-turnos";

    // Hours between update checks while the program stays open.
    public double UpdateCheckIntervalHours { get; set; } = 2;

    public static readonly string MachineOverrideFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Oficialia", "appsettings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip, // allows // comments in the file
        AllowTrailingCommas = true,
    };

    public static AppSettings Load(string path)
    {
        var settings = File.Exists(path)
            ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings()
            : new AppSettings();
        ApplyMachineOverride(settings);
        return settings;
    }

    // Only the values present in the override file replace the shipped ones.
    private static void ApplyMachineOverride(AppSettings settings)
    {
        try
        {
            if (!File.Exists(MachineOverrideFile))
            {
                return;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(MachineOverrideFile),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                switch (property.Name.ToLowerInvariant())
                {
                    case "apibaseurl":
                        settings.ApiBaseUrl = property.Value.GetString() ?? settings.ApiBaseUrl;
                        break;
                    case "requesttimeoutseconds":
                        settings.RequestTimeoutSeconds = property.Value.GetInt32();
                        break;
                    case "updatesrepositoryurl":
                        settings.UpdatesRepositoryUrl = property.Value.GetString() ?? settings.UpdatesRepositoryUrl;
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // A broken override must not stop the program: the shipped settings still work.
        }
    }
}
