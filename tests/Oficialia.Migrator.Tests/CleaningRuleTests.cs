using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Cleaning.Rules;

namespace Oficialia.Migrator.Tests;

// One group of tests per cleaning rule. All data is synthetic (LegacyRowBuilder).
public sealed class CleaningRuleTests
{
    private const short Year = 2026;

    private static readonly TimeZoneInfo MexicoCity = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    // Helper: the issue codes found, to assert on them easily.
    private static List<string> Codes(RowContext row) => row.Issues.Select(i => i.Code).ToList();

    // ---------- TurnAndFolioRule ----------

    [Fact]
    public void Turn_and_folio_that_match_produce_no_issues()
    {
        var row = new LegacyRowBuilder().Folio("0037-2026O").Turno("37").Run(new TurnAndFolioRule(Year));

        Assert.Equal(37, row.Draft.TurnNumber);
        Assert.Equal("0037-2026O", row.Draft.LegacyFolio);
        Assert.Empty(row.Issues);
    }

    [Fact]
    public void Mistyped_folio_uses_the_turn_and_is_flagged_for_review()
    {
        var row = new LegacyRowBuilder().Folio("0011-2026O").Turno("13").Run(new TurnAndFolioRule(Year));

        Assert.Equal(13, row.Draft.TurnNumber);
        Assert.Contains("folio.turn_mismatch", Codes(row));
        Assert.True(row.NeedsReview);
    }

    [Fact]
    public void Empty_folio_takes_the_turn_without_needing_review()
    {
        var row = new LegacyRowBuilder().Folio("").Turno("1403").Run(new TurnAndFolioRule(Year));

        Assert.Equal(1403, row.Draft.TurnNumber);
        Assert.Equal(["folio.empty"], Codes(row));
        Assert.False(row.NeedsReview);
    }

    [Fact]
    public void Folio_year_typo_uses_the_file_year()
    {
        var row = new LegacyRowBuilder().Folio("0005-206O").Turno("5").Run(new TurnAndFolioRule(Year));

        Assert.Equal(Year, row.Draft.Year);
        Assert.Equal(["folio.year_typo"], Codes(row));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("12.5")]
    public void Invalid_turn_leaves_the_document_without_folio(string turno)
    {
        var row = new LegacyRowBuilder().Turno(turno).Run(new TurnAndFolioRule(Year));

        Assert.Null(row.Draft.TurnNumber);
        Assert.Contains("turn.invalid", Codes(row));
    }

    // ---------- DatesRule ----------

    [Fact]
    public void Local_Mexico_City_times_are_stored_as_utc()
    {
        // Mexico City is UTC-6 all year (no daylight saving time since 2022).
        var row = new LegacyRowBuilder()
            .FechaRecibido("2026-02-06 00:00:00")
            .FechaTurnado("2026-02-06 10:30:00")
            .Run(new TurnAndFolioRule(Year), new DatesRule(MexicoCity));

        Assert.Equal(new DateTime(2026, 2, 6, 6, 0, 0, DateTimeKind.Utc), row.Draft.ReceivedAtUtc);
        Assert.Equal(new DateTime(2026, 2, 6, 16, 30, 0, DateTimeKind.Utc), row.Draft.AssignedAtUtc);
        Assert.Empty(row.Issues);
    }

    [Fact]
    public void Assigned_before_received_is_flagged()
    {
        var row = new LegacyRowBuilder()
            .FechaRecibido("2026-04-17 00:00:00")
            .FechaTurnado("2026-04-10 00:00:00")
            .Run(new TurnAndFolioRule(Year), new DatesRule(MexicoCity));

        Assert.Contains("date.assigned_before_received", Codes(row));
    }

    [Fact]
    public void Missing_received_date_is_flagged()
    {
        var row = new LegacyRowBuilder().FechaRecibido("").Run(new TurnAndFolioRule(Year), new DatesRule(MexicoCity));

        Assert.Null(row.Draft.ReceivedAtUtc);
        Assert.Contains("date.received_missing", Codes(row));
    }

    // ---------- CatalogIdsRule ----------

    private static CatalogIdsRule CatalogRule()
    {
        var known = new KnownCatalogIds();
        known.Add("sector", [1, 18, 25]);
        known.Add("municipality", [47]);
        return new CatalogIdsRule(known);
    }

    [Fact]
    public void Known_legacy_ids_map_directly()
    {
        var row = new LegacyRowBuilder().Sector("18").Municipio("47").Run(CatalogRule());

        Assert.Equal(18, row.Draft.SectorId);
        Assert.Equal(47, row.Draft.MunicipalityId);
        Assert.Empty(row.Issues);
    }

    [Fact]
    public void Unknown_legacy_id_is_left_empty_and_flagged()
    {
        var row = new LegacyRowBuilder().Municipio("999").Run(CatalogRule());

        Assert.Null(row.Draft.MunicipalityId);
        Assert.Contains("catalog.unknown_municipality", Codes(row));
    }

    [Fact]
    public void Sector_placeholder_14_becomes_empty_without_review()
    {
        var row = new LegacyRowBuilder().Sector("14").Run(CatalogRule());

        Assert.Null(row.Draft.SectorId);
        Assert.Equal(["catalog.sector_placeholder"], Codes(row));
        Assert.False(row.NeedsReview);
    }

    // ---------- AssignmentRule ----------

    [Fact]
    public void Several_areas_separated_by_slash_become_several_assignments()
    {
        var row = new LegacyRowBuilder()
            .RemitidoA("Unidad de Asuntos Jurídicos / Despacho de la Delegación")
            .Run(new AssignmentRule());

        Assert.Equal(["Unidad de Asuntos Jurídicos", "Despacho de la Delegación"], row.Draft.Units);
    }

    [Fact]
    public void Placeholder_with_slash_is_not_split_into_fake_areas()
    {
        // "S/D" must not become two areas called "S" and "D".
        var row = new LegacyRowBuilder().RemitidoA("S/D").AreaRemitido("").Run(new AssignmentRule());

        Assert.Empty(row.Draft.Units);
        Assert.Contains("assignment.missing", Codes(row));
    }

    [Fact]
    public void Same_area_in_both_columns_is_assigned_once_and_aliases_apply()
    {
        var row = new LegacyRowBuilder()
            .RemitidoA("Unidad de Asunto Jurídicos")   // alias -> "Asuntos"
            .AreaRemitido("Unidad de Asuntos Juridicos") // same key, different accent
            .Run(new AssignmentRule());

        Assert.Equal(["Unidad de Asuntos Jurídicos"], row.Draft.Units);
    }

    // ---------- AnnexRule ----------

    [Theory]
    [InlineData("2 Fojas", 2, "2 Fojas")]
    [InlineData("1 Foja", 1, "1 Foja")]
    [InlineData("11 Fojas + 3 sobres", 11, "11 Fojas + 3 sobres")]
    [InlineData("03 anexos", null, "03 anexos")]          // annexes are not pages
    [InlineData("Copia de sentencia", null, "Copia de sentencia")]
    [InlineData("S/A", null, null)]
    [InlineData("Sin anexos", null, null)]
    public void Annex_text_is_kept_and_pages_extracted(string anexos, int? pages, string? note)
    {
        var row = new LegacyRowBuilder().Anexos(anexos).Run(new AnnexRule());

        Assert.Equal(pages, row.Draft.AnnexPages);
        Assert.Equal(note, row.Draft.AnnexNote);
    }

    [Fact]
    public void Phone_number_typed_in_annexes_is_flagged()
    {
        var row = new LegacyRowBuilder().Anexos("7710000000").Run(new AnnexRule());

        Assert.Contains("annex.looks_like_phone", Codes(row));
    }

    // ---------- FileLinksRule ----------

    [Theory]
    [InlineData(@"\\srv\a.pdf#\\srv\a.pdf#", @"\\srv\a.pdf")]   // Access "display#address#"
    [InlineData(@"nombre#\\srv\b.pdf#", @"\\srv\b.pdf")]
    [InlineData(@"\\srv\c.pdf", @"\\srv\c.pdf")]               // bare path
    [InlineData("", null)]
    public void Hyperlink_address_is_parsed(string hyperlink, string? expected) =>
        Assert.Equal(expected, FileLinksRule.ParseAddress(hyperlink));

    [Fact]
    public void Path_on_a_local_disk_is_kept_but_marked_unreachable()
    {
        var row = new LegacyRowBuilder()
            .Hipervinculo(@"C:\Users\someone\Desktop\Scan\x.pdf#C:\Users\someone\Desktop\Scan\x.pdf#")
            .Run(new FileLinksRule());

        var file = Assert.Single(row.Draft.Files);
        Assert.False(file.IsReachable);
        Assert.Equal("x.pdf", file.OriginalName);
        Assert.Contains("file.local_scan", Codes(row));
    }
}
