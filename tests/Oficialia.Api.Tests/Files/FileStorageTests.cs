using System.Text;
using Microsoft.Extensions.Configuration;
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

    [Theory]
    [InlineData(@"\\192.168.112.230\oficialia\2026\OFICIOS\0001-2026O.pdf", @"F:\OFICIALIA\2026\OFICIOS\0001-2026O.pdf")]
    [InlineData(@"\\192.168.112.230\OFICIALIA\2026\a.pdf", @"F:\OFICIALIA\2026\a.pdf")]   // case-insensitive
    [InlineData(@"F:\OFICIALIA\2027\OFICIOS\0002-2027.pdf", @"F:\OFICIALIA\2027\OFICIOS\0002-2027.pdf")] // already local
    [InlineData(@"C:\Users\x\Desktop\Scan\b.pdf", @"C:\Users\x\Desktop\Scan\b.pdf")] // no alias applies
    public void Legacy_share_paths_are_read_from_the_local_folder(string stored, string expected)
    {
        var options = new FileStorageOptions
        {
            PathAliases = [new PathAlias { From = @"\\192.168.112.230\oficialia", To = @"F:\OFICIALIA" }],
        };

        Assert.Equal(expected, options.Resolve(stored));
    }

    [Fact]
    public void Server_config_written_by_install_script_binds_the_aliases()
    {
        // Same JSON shape that deploy/install-api.ps1 writes to appsettings.Production.json.
        const string json = """
            { "Files": { "RootPath": "F:\\OFICIALIA",
                         "PathAliases": [ { "From": "\\\\192.168.112.230\\oficialia", "To": "F:\\OFICIALIA" } ] } }
            """;
        var config = new ConfigurationBuilder().AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json))).Build();

        var options = config.GetSection("Files").Get<FileStorageOptions>()!;

        Assert.Equal(@"F:\OFICIALIA", options.RootPath);
        Assert.Equal(@"F:\OFICIALIA\2026\x.pdf", options.Resolve(@"\\192.168.112.230\oficialia\2026\x.pdf"));
    }

    [Fact]
    public async Task Aliased_path_opens_the_file_at_its_new_location()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "a.pdf"), "%PDF-1.4");
            var storage = new FileSystemStorage(new FileStorageOptions
            {
                PathAliases = [new PathAlias { From = "/share-que-ya-no-existe", To = folder }],
            });

            await using var stream = await storage.OpenReadAsync("/share-que-ya-no-existe/a.pdf", default);

            Assert.NotNull(stream);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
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
