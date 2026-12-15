using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Dashboard;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

// One bar of a chart. Max = the largest value of that chart: the view draws Count / Max.
// Max 0 = only text and number, without a bar.
// Detail = full text shown when the mouse is over the bar.
public sealed record ChartBar(string Label, int Count, int Max, string Detail)
{
    // Months without documents show no number, to keep the chart clean.
    public string CountText => Count == 0 ? "" : Count.ToString("N0", CultureInfo.InvariantCulture);
}

// Inicio: number cards and three charts (per month, per area, per sector).
public sealed partial class DashboardPageViewModel(IApiClient api) : PageViewModel
{
    // Longer lists are cut: the last row adds up the rest ("Otras 14 áreas"). It has no bar:
    // the sum of many is often larger than the first place and would shrink all the others.
    public const int MaxBars = 8;

    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    public override string Title => UiText.NavDashboard;

    [ObservableProperty]
    private DashboardDto? _dashboard;

    [ObservableProperty]
    private IReadOnlyList<ChartBar> _byMonth = [];

    [ObservableProperty]
    private IReadOnlyList<ChartBar> _byUnit = [];

    [ObservableProperty]
    private IReadOnlyList<ChartBar> _bySector = [];

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var data = await api.GetDashboardAsync(null);
        Dashboard = data;
        ByMonth = Months(data.ByMonth);
        ByUnit = Top(data.ByUnit, UiText.OtherUnits);
        BySector = Top(data.BySector, UiText.OtherSectors);
    });

    // The server only sends months with documents; the chart always shows the 12.
    private static List<ChartBar> Months(List<CountItem> items)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var counts = items.ToDictionary(i => int.Parse(i.Label, CultureInfo.InvariantCulture), i => i.Count);
        var max = counts.Values.Max();
        return Enumerable.Range(1, 12).Select(month =>
        {
            var name = Spanish.DateTimeFormat.GetMonthName(month);
            var count = counts.GetValueOrDefault(month);
            return new ChartBar(name[..3], count, max, Describe(name, count));
        }).ToList();
    }

    // Items arrive sorted from most to least.
    private static List<ChartBar> Top(List<CountItem> items, string othersText)
    {
        var max = items.Count == 0 ? 0 : items[0].Count;
        var shown = items.Count > MaxBars ? MaxBars - 1 : items.Count;
        var bars = items.Take(shown).Select(i => new ChartBar(i.Label, i.Count, max, Describe(i.Label, i.Count))).ToList();
        if (shown < items.Count)
        {
            var label = string.Format(CultureInfo.InvariantCulture, othersText, items.Count - shown);
            var count = items.Skip(shown).Sum(i => i.Count);
            bars.Add(new ChartBar(label, count, 0, Describe(label, count)));
        }

        return bars;
    }

    private static string Describe(string label, int count) =>
        string.Format(CultureInfo.InvariantCulture, count == 1 ? UiText.BarDetailOne : UiText.BarDetail, label, count);
}
