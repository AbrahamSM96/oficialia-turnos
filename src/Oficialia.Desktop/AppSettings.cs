using System.IO;
using System.Text.Json;

namespace Oficialia.Desktop;

// Settings read from appsettings.json next to Oficialia.exe (IT edits it per office).
public sealed class AppSettings
{
    // Address of the API, e.g. http://192.168.112.10:5102/ (must end with "/").
    public string ApiBaseUrl { get; set; } = "http://localhost:5102/";

    public int RequestTimeoutSeconds { get; set; } = 30;

    // Official phrase printed on the slips of each year.
    public Dictionary<string, string> YearMottos { get; set; } = [];

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip, // allows // comments in the file
            AllowTrailingCommas = true,
        };
        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), options) ?? new AppSettings();
    }
}
