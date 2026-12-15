using Oficialia.Api.Features.Files;

namespace Oficialia.Api.Tests.Files;

// Storage behavior that needs no database or HTTP.
public sealed class FileStorageTests
{
    [Fact]
    public async Task Missing_file_is_null_not_an_error()
    {
        var storage = new FileSystemStorage(new FileStorageOptions());

        Assert.Null(await storage.OpenReadAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"), default));
    }

    [Fact]
    public async Task Unusable_folder_is_reported_as_unavailable()
    {
        // A file where a folder is expected: creating folders inside it fails, like a broken share.
        var blocker = Path.GetTempFileName();
        try
        {
            var storage = new FileSystemStorage(new FileStorageOptions { RootPath = blocker });

            await Assert.ThrowsAsync<FileServerUnavailableException>(
                () => storage.SaveAsync(new MemoryStream([1]), "2026", "a.pdf", default));
        }
        finally
        {
            File.Delete(blocker);
        }
    }
}
