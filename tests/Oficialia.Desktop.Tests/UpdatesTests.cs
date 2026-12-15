using Oficialia.Desktop.Core.Updates;

namespace Oficialia.Desktop.Tests;

// Automatic updates without GitHub or Velopack: a fake update service and a temp folder.
public sealed class UpdatesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "oficialia-whatsnew-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private sealed class FakeUpdates : IUpdateService
    {
        public string CurrentVersion { get; set; } = "1.2.0";
        public AvailableUpdate? Next { get; set; }
        public Exception? Failure { get; set; }
        public int Checks { get; private set; }
        public int Restarts { get; private set; }
        public string? Notes { get; set; }

        public Task<AvailableUpdate?> CheckAndDownloadAsync(CancellationToken ct)
        {
            Checks++;
            return Failure is null ? Task.FromResult(Next) : Task.FromException<AvailableUpdate?>(Failure);
        }

        public void RestartToApply() => Restarts++;

        public string? TakeWhatsNew() => Notes;
    }

    // ------------------------------------------------------------ UpdatesViewModel

    [Fact]
    public async Task Downloaded_update_shows_the_notice_with_its_version()
    {
        var updates = new FakeUpdates { Next = new AvailableUpdate("1.3.0") };
        var vm = new UpdatesViewModel(updates);

        await vm.CheckAsync(CancellationToken.None);

        Assert.True(vm.HasReadyUpdate);
        Assert.Contains("1.3.0", vm.ReadyUpdateText);
    }

    [Fact]
    public async Task No_internet_is_silent_and_retried_later()
    {
        var updates = new FakeUpdates { Failure = new HttpRequestException("sin red") };
        var vm = new UpdatesViewModel(updates);

        await vm.CheckAsync(CancellationToken.None);   // must not throw
        updates.Failure = null;
        updates.Next = new AvailableUpdate("1.3.0");
        await vm.CheckAsync(CancellationToken.None);

        Assert.True(vm.HasReadyUpdate);
        Assert.Equal(2, updates.Checks);
    }

    [Fact]
    public async Task Once_downloaded_it_stops_checking()
    {
        var updates = new FakeUpdates { Next = new AvailableUpdate("1.3.0") };
        var vm = new UpdatesViewModel(updates);

        await vm.CheckAsync(CancellationToken.None);
        await vm.CheckAsync(CancellationToken.None);

        Assert.Equal(1, updates.Checks);
    }

    [Fact]
    public async Task Restart_waits_for_unsaved_changes_decision()
    {
        var updates = new FakeUpdates { Next = new AvailableUpdate("1.3.0") };
        var vm = new UpdatesViewModel(updates);
        await vm.CheckAsync(CancellationToken.None);

        vm.CanRestart = () => false;   // person chose to stay on the form
        vm.RestartNowCommand.Execute(null);
        vm.CanRestart = () => true;
        vm.RestartNowCommand.Execute(null);

        Assert.Equal(1, updates.Restarts);
    }

    [Fact]
    public void Release_notes_appear_once_after_an_update_as_plain_text()
    {
        var vm = new UpdatesViewModel(new FakeUpdates { CurrentVersion = "1.3.0", Notes = "### Corregido\n- **Lista** más rápida" });

        vm.ShowWhatsNewIfUpdated();

        Assert.True(vm.HasWhatsNew);
        Assert.Equal("Corregido\n•  Lista más rápida", vm.WhatsNew);
        Assert.Equal("Novedades de la versión 1.3.0", vm.WhatsNewTitle);
        vm.DismissWhatsNewCommand.Execute(null);
        Assert.False(vm.HasWhatsNew);
    }

    [Fact]
    public void Version_is_shown_for_support()
    {
        var vm = new UpdatesViewModel(new FakeUpdates { CurrentVersion = "1.2.0" });

        Assert.Equal("Versión 1.2.0", vm.CurrentVersionText);
    }

    // ------------------------------------------------------------ WhatsNewStore

    [Fact]
    public void Fresh_install_shows_no_notes()
    {
        var store = new WhatsNewStore(_folder);
        store.SaveNotes("1.0.0", "- algo");

        Assert.Null(store.TakeUnseen("1.0.0"));
    }

    [Fact]
    public void Notes_of_the_new_version_are_shown_once_after_updating()
    {
        var store = new WhatsNewStore(_folder);
        store.TakeUnseen("1.2.0");                // version 1.2.0 already ran
        store.SaveNotes("1.3.0", "- nuevo filtro"); // 1.3.0 downloaded

        Assert.Equal("- nuevo filtro", store.TakeUnseen("1.3.0"));  // first run of 1.3.0
        Assert.Null(store.TakeUnseen("1.3.0"));                     // second run
    }

    [Fact]
    public void Update_without_saved_notes_shows_nothing()
    {
        var store = new WhatsNewStore(_folder);
        store.TakeUnseen("1.2.0");

        Assert.Null(store.TakeUnseen("1.3.0"));
    }

    // ------------------------------------------------------------ ReleaseNotesText

    [Theory]
    [InlineData("## Nuevo", "Nuevo")]
    [InlineData("- Filtro por área", "•  Filtro por área")]
    [InlineData("* **Volante** en PDF", "•  Volante en PDF")]
    [InlineData("Ver [detalle](https://github.com/x)", "Ver detalle")]
    [InlineData("Usa `Ctrl+F`", "Usa Ctrl+F")]
    public void Markdown_becomes_readable_plain_text(string markdown, string expected) =>
        Assert.Equal(expected, ReleaseNotesText.ToPlain(markdown));

    [Fact]
    public void Extra_blank_lines_are_collapsed()
    {
        Assert.Equal("Nuevo\n\n•  A", ReleaseNotesText.ToPlain("\n### Nuevo\n\n\n\n- A\n\n"));
    }
}
