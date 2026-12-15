using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Dashboard;
using Oficialia.Shared.Users;

namespace Oficialia.Desktop.Tests;

// Dashboard charts and the two admin pages (catalogs, users).
public sealed class AdminPagesTests
{
    private readonly FakeApi _api = new();
    private readonly FakeDialogs _dialogs = new();

    private static List<CountItem> Items(params int[] counts) =>
        counts.Select((c, i) => new CountItem { Label = $"Área {i + 1}", Count = c }).ToList();

    [Fact]
    public async Task Month_chart_always_has_the_twelve_months()
    {
        _api.Dashboard = new DashboardDto { ByMonth = [new() { Label = "02", Count = 40 }, new() { Label = "12", Count = 1 }] };
        var page = new DashboardPageViewModel(_api);

        await page.LoadAsync();

        Assert.Equal(12, page.ByMonth.Count);
        Assert.Equal(("ene", ""), (page.ByMonth[0].Label, page.ByMonth[0].CountText));
        Assert.Equal("febrero: 40 oficios", page.ByMonth[1].Detail);
        Assert.Equal("diciembre: 1 oficio", page.ByMonth[11].Detail);
        Assert.All(page.ByMonth, b => Assert.Equal(40, b.Max));
    }

    [Fact]
    public async Task Long_lists_add_up_the_rest_in_the_last_bar()
    {
        _api.Dashboard = new DashboardDto { ByUnit = Items(50, 9, 8, 7, 6, 5, 4, 3, 2, 1), BySector = Items(3, 2) };
        var page = new DashboardPageViewModel(_api);

        await page.LoadAsync();

        Assert.Equal(DashboardPageViewModel.MaxBars, page.ByUnit.Count);
        Assert.Equal(("Otras 3 áreas", 6), (page.ByUnit[^1].Label, page.ByUnit[^1].Count));
        Assert.Equal((50, 0), (page.ByUnit[0].Max, page.ByUnit[^1].Max));   // the sum has no bar
        Assert.Equal(95, page.ByUnit.Sum(b => b.Count));   // nothing is lost
        Assert.Equal(2, page.BySector.Count);
        Assert.Empty(page.ByMonth);
    }

    [Fact]
    public async Task Catalog_item_is_edited_and_the_cache_reloaded()
    {
        var cache = new CatalogCache(_api);
        var page = new CatalogsPageViewModel(_api, cache, _dialogs);
        await page.LoadAsync();
        var loads = _api.CatalogCalls;

        page.SelectedItem = page.Items.First();
        Assert.Equal("Jurídico", page.Name);
        page.Name = "Asuntos Jurídicos";
        page.IsActive = false;
        await page.SaveCommand.ExecuteAsync(null);

        var saved = _api.SavedItem!.Value;
        Assert.Equal((CatalogNames.OrganizationalUnit, 1), (saved.Catalog, saved.Id));
        Assert.Equal(("Asuntos Jurídicos", false), (saved.Request.Name, saved.Request.IsActive));
        Assert.Equal(loads + 1, _api.CatalogCalls);
        Assert.Null(page.SelectedItem);
        Assert.NotNull(page.SuccessMessage);
    }

    [Fact]
    public async Task Catalog_editor_marks_errors_and_protects_typed_text()
    {
        var page = new CatalogsPageViewModel(_api, new CatalogCache(_api), _dialogs);
        await page.LoadAsync();
        Assert.True(page.CanLeave());

        page.SortOrder = "x";
        await page.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(page.Errors["Name"]);
        Assert.Equal(UiText.OnlyNumbers, page.Errors["SortOrder"]);
        Assert.Null(_api.SavedItem);
        _dialogs.Answer = false;
        Assert.False(page.CanLeave());
    }

    [Fact]
    public async Task New_user_needs_a_temporary_password()
    {
        var page = new UsersPageViewModel(_api, _dialogs);
        await page.LoadAsync();
        page.FullName = "Persona Ficticia";
        page.Username = "ficticia";

        await page.SaveCommand.ExecuteAsync(null);
        Assert.NotNull(page.Errors["TemporaryPassword"]);
        Assert.Null(_api.CreatedUser);

        page.Password = "Temporal-123";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(("ficticia", Roles.Capturista), (_api.CreatedUser!.Username, _api.CreatedUser.Role));
        Assert.Equal("", page.Password);
    }

    [Fact]
    public async Task Editing_a_user_resets_the_password_only_when_one_is_typed()
    {
        _api.Users.Add(new UserDto { Id = 5, FullName = "Persona Ficticia", Username = "ficticia", Role = Roles.Capturista, IsActive = true });
        var page = new UsersPageViewModel(_api, _dialogs);
        await page.LoadAsync();

        page.SelectedUser = page.Users[0];
        page.IsActive = false;
        await page.SaveCommand.ExecuteAsync(null);
        Assert.False(_api.UpdatedUser!.IsActive);
        Assert.Null(_api.ResetPassword);

        page.SelectedUser = page.Users[0];
        page.Password = "Temporal-123";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Temporal-123", _api.ResetPassword);
    }
}
