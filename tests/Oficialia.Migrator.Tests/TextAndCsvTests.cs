using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Legacy;

namespace Oficialia.Migrator.Tests;

public sealed class TextAndCsvTests
{
    [Theory]
    [InlineData("  Hola   mundo ", "Hola mundo")]   // trims and collapses spaces
    [InlineData("línea\nnueva", "línea nueva")]     // line breaks become spaces
    [InlineData("S/D", null)]                       // placeholders become null
    [InlineData("s/a", null)]
    [InlineData("*", null)]
    [InlineData(".", null)]
    [InlineData("   ", null)]
    public void Clean_trims_and_turns_placeholders_into_null(string input, string? expected) =>
        Assert.Equal(expected, Text.Clean(input));

    [Fact]
    public void Key_ignores_accents_case_and_spaces() =>
        Assert.Equal(Text.Key("Unidad de Asuntos  JURIDICOS"), Text.Key("Unidad de Asuntos Jurídicos"));

    [Theory]
    [InlineData("asuntos", "asunto", 1)]
    [InlineData("igual", "igual", 0)]
    [InlineData("delgacion", "delegacion", 1)]
    public void EditDistance_counts_single_letter_edits(string a, string b, int expected) =>
        Assert.Equal(expected, Text.EditDistance(a, b));

    [Fact]
    public async Task Csv_reads_quoted_commas_line_breaks_and_escaped_quotes()
    {
        const string input = "A,B\n\"uno, dos\",\"dice \"\"hola\"\"\nadiós\"\n,último\n";

        var records = await Csv.ReadAllAsync(new StringReader(input), CancellationToken.None);

        Assert.Equal(3, records.Count);
        Assert.Equal(["uno, dos", "dice \"hola\"\nadiós"], records[1]);
        Assert.Equal(["", "último"], records[2]);
    }
}
