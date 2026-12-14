using System.Security.Cryptography;

namespace Oficialia.Api.Features.Files;

// Settings from the "Files" section of appsettings.json.
public sealed class FileStorageOptions
{
    // Where new PDFs are saved. On the server: the existing share
    // \\192.168.112.230\oficialia (user decision); in development: a local folder.
    public string RootPath { get; set; } = "";

    public int MaxSizeMb { get; set; } = 25;
}

// Result of saving a file.
public sealed record SavedFile(string StoragePath, long SizeBytes, string Sha256);

// Where scanned PDFs are stored. Interface so tests can use a temporary folder and a
// different storage could be added later without touching the endpoints.
public interface IFileStorage
{
    Task<SavedFile> SaveAsync(Stream content, string folder, string fileName, CancellationToken ct);

    // null when the file is not reachable (deleted, or the share is not mounted).
    Stream? OpenRead(string storagePath);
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
        Directory.CreateDirectory(directory);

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

    public Stream? OpenRead(string storagePath)
    {
        try
        {
            return File.Exists(storagePath) ? File.OpenRead(storagePath) : null;
        }
        catch (IOException)
        {
            return null; // share offline, file locked...
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
