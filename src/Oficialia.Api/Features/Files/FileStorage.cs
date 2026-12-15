using System.Security.Cryptography;

namespace Oficialia.Api.Features.Files;

// Settings from the "Files" section of appsettings.json.
public sealed class FileStorageOptions
{
    // Where new PDFs are saved. On the server: the existing share
    // \\192.168.112.230\oficialia (user decision); in development: a local folder.
    public string RootPath { get; set; } = "";

    public int MaxSizeMb { get; set; } = 25;

    // Windows can take more than 20 seconds to give up on a share that does not answer.
    // After this time we answer "not available" instead of leaving the person waiting.
    public int TimeoutSeconds { get; set; } = 8;
    // Stored paths that must be read from somewhere else. On the server the API runs on the
    // same PC as the share, so legacy paths "\\192.168.112.230\oficialia\2026\..." are read
    // from the local folder "F:\OFICIALIA\2026\..." (faster, no network permissions).
    public List<PathAlias> PathAliases { get; set; } = [];

    // Applies the first alias whose From is a prefix of the path (ignoring case).
    public string Resolve(string storedPath)
    {
        foreach (var alias in PathAliases)
        {
            if (alias.From.Length > 0 && storedPath.StartsWith(alias.From, StringComparison.OrdinalIgnoreCase))
            {
                return alias.To + storedPath[alias.From.Length..];
            }
        }

        return storedPath;
    }
}

// "From" prefix replaced by "To", e.g. \\192.168.112.230\oficialia -> F:\OFICIALIA.
public sealed class PathAlias
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
}

// The folder or share does not answer (server off, no network). Becomes a 503.
public sealed class FileServerUnavailableException(Exception inner) : Exception("File storage is not reachable.", inner);

// Result of saving a file.
public sealed record SavedFile(string StoragePath, long SizeBytes, string Sha256);

// Where scanned PDFs are stored. Interface so tests can use a temporary folder and a
// different storage could be added later without touching the endpoints.
public interface IFileStorage
{
    Task<SavedFile> SaveAsync(Stream content, string folder, string fileName, CancellationToken ct);

    // null when the file does not exist (deleted or moved).
    // Throws FileServerUnavailableException when the share itself does not answer.
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct);
}

// Stores files in a folder of the file system. A UNC path (\\server\share) is just a
// path on Windows, so the same class serves the network share and a local disk.
public sealed class FileSystemStorage(FileStorageOptions options) : IFileStorage
{
    public async Task<SavedFile> SaveAsync(Stream content, string folder, string fileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.RootPath))
        {
            throw new InvalidOperationException("Files:RootPath is not configured.");
        }

        var directory = Path.Combine(options.RootPath, folder);
        // First contact with the share: here is where an unreachable server shows up.
        await WithTimeoutAsync(() => Directory.CreateDirectory(directory), ct);

        // Never overwrite: "0037-2026.pdf" exists -> "0037-2026_2.pdf".
        var path = Path.Combine(directory, fileName);
        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var n = 2; File.Exists(path); n++)
        {
            path = Path.Combine(directory, $"{name}_{n}{extension}");
        }

        // Copies the upload to disk while computing its SHA-256 fingerprint.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
            }
        }

        return new SavedFile(path, new FileInfo(path).Length, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken ct) => WithTimeoutAsync<Stream?>(() =>
    {
        try
        {
            return File.OpenRead(options.Resolve(storagePath));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return null;
        }
    }, ct);

    // File operations have no "cancel", so a stuck one is left behind in its own thread and
    // ends by itself when Windows gives up.
    private async Task<T> WithTimeoutAsync<T>(Func<T> operation, CancellationToken ct)
    {
        var work = Task.Run(operation, ct);
        try
        {
            return await work.WaitAsync(TimeSpan.FromSeconds(options.TimeoutSeconds), ct);
        }
        catch (TimeoutException ex)
        {
            // If it succeeds late, close the file nobody is waiting for; also observes errors.
            _ = work.ContinueWith(t => { if (t.IsCompletedSuccessfully) { (t.Result as IDisposable)?.Dispose(); } else { _ = t.Exception; } }, TaskScheduler.Default);
            throw new FileServerUnavailableException(ex);
        }
        catch (IOException ex)
        {
            throw new FileServerUnavailableException(ex); // "network path not found"...
        }
    }
}
