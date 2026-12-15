using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace Oficialia.Desktop.Tests;

// Checks the color files (Themes/Light.xaml, Dark.xaml) by reading them as plain XML, so
// it also runs where WPF does not exist (macOS).
public sealed class ThemeTests
{
    private static Dictionary<string, string> Load(string theme, [CallerFilePath] string thisFile = "")
    {
        var path = Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src", "Oficialia.Desktop", "Themes", theme + ".xaml");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return XDocument.Load(path).Root!.Elements().ToDictionary(e => e.Attribute(x + "Key")!.Value, e => e.Attribute("Color")!.Value);
    }

    // WCAG 2 formulas: relative luminance of each color, then their ratio (1 to 21).
    private static double Luminance(string hex)
    {
        double Channel(int start)
        {
            var c = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }

    private static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Fact]
    public void Both_themes_define_the_same_colors() =>
        Assert.Equal(Load("Light").Keys.Order(), Load("Dark").Keys.Order());

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Text_keeps_the_AA_contrast(string theme)
    {
        var colors = Load(theme);
        string[] surfaces = ["WindowBackground", "PanelBackground", "InputBackground", "HoverBackground", "SelectedBackground"];
        string[] onSurfaces = ["TextPrimary", "TextSecondary", "AccentPrimary"];
        string[] messages = ["Success", "Warning", "Info", "DangerText"];
        string[] sidebar = ["SidebarBackground", "SidebarHover", "SidebarSelected"];
        string[] onSidebar = ["SidebarText", "SidebarTextSecondary", "SidebarAccent"];

        var pairs = surfaces.SelectMany(b => onSurfaces.Select(t => (Text: t, Back: b)))
            .Concat(surfaces.Take(2).SelectMany(b => messages.Select(t => (Text: t, Back: b))))
            .Concat(sidebar.SelectMany(b => onSidebar.Select(t => (Text: t, Back: b))))
            .Append((Text: "ActionText", Back: "ActionBackground"))
            .Concat(Enumerable.Range(1, 4).Select(i => (Text: $"Kpi{i}Text", Back: $"Kpi{i}Background")));

        var failing = pairs.Select(p => (p, Ratio: Contrast(colors[p.Text], colors[p.Back]))).Where(r => r.Ratio < 4.5)
            .Select(r => $"{r.p.Text} on {r.p.Back}: {r.Ratio:F2}");
        Assert.Empty(failing);

        // Chart bars and borders that show where to type need 3:1.
        Assert.True(Contrast(colors["ChartBar"], colors["PanelBackground"]) >= 3);
        Assert.True(Contrast(colors["InputBorder"], colors["InputBackground"]) >= 3);
    }
}
