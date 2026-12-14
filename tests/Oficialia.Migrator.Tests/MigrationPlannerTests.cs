using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Cleaning.Rules;
using Oficialia.Migrator.Planning;

namespace Oficialia.Migrator.Tests;

// Rules that need to look at all rows together.
public sealed class MigrationPlannerTests
{
    private static MigrationPlanner Planner() =>
        new([new TurnAndFolioRule(2026), new DatesRule(TimeZoneInfo.Utc), new SenderRule(), new AssignmentRule()]);

    [Fact]
    public void Repeated_turn_keeps_the_first_row_and_flags_the_second()
    {
        var plan = Planner().Plan(
        [
            new LegacyRowBuilder().RowNumber(1).Turno("1403").Folio("").Build(),
            new LegacyRowBuilder().RowNumber(2).Turno("1403").Folio("").Build(),
        ]);

        Assert.Equal(1403, plan.Rows[0].Draft.TurnNumber);
        Assert.Null(plan.Rows[1].Draft.TurnNumber);
        Assert.Contains(plan.Rows[1].Issues, i => i.Code == "turn.duplicate");
    }

    [Fact]
    public void Same_sender_typed_with_different_accents_is_merged_keeping_newest_phone()
    {
        var plan = Planner().Plan(
        [
            new LegacyRowBuilder().RowNumber(1).Turno("1").Folio("0001-2026")
                .Sender("PÉREZ", "LÓPEZ", "ANA", "Directora").Telefono("1111111111")
                .FechaRecibido("2026-01-10 00:00:00").Build(),
            new LegacyRowBuilder().RowNumber(2).Turno("2").Folio("0002-2026")
                .Sender("Perez", "Lopez", "Ana", "directora").Telefono("2222222222")
                .FechaRecibido("2026-03-10 00:00:00").Build(),
        ]);

        var sender = Assert.Single(plan.Senders);
        Assert.Equal("2222222222", sender.Phone);              // newest row wins
        Assert.Same(plan.Rows[0].Draft.Sender, plan.Rows[1].Draft.Sender);
        Assert.Equal(2, plan.SenderMentions);
    }

    [Fact]
    public void Area_spelled_differently_gets_the_most_used_spelling()
    {
        var plan = Planner().Plan(
        [
            new LegacyRowBuilder().RowNumber(1).Turno("1").RemitidoA("Recursos Humanos").Build(),
            new LegacyRowBuilder().RowNumber(2).Turno("2").RemitidoA("Recursos Humanos").Build(),
            new LegacyRowBuilder().RowNumber(3).Turno("3").RemitidoA("RECURSOS HUMANOS").Build(),
        ]);

        Assert.Equal(["Recursos Humanos"], plan.Units);
        Assert.All(plan.Rows, r => Assert.Equal(["Recursos Humanos"], r.Draft.Units));
    }

    [Fact]
    public void Near_duplicate_names_are_listed_for_review_not_merged()
    {
        var plan = Planner().Plan(
        [
            new LegacyRowBuilder().RowNumber(1).Turno("1").RemitidoA("Coordinación Regional Norte").Build(),
            new LegacyRowBuilder().RowNumber(2).Turno("2").RemitidoA("Coordinacion Regional Nort").Build(),
        ]);

        Assert.Equal(2, plan.Units.Count);
        var pair = Assert.Single(plan.NearDuplicates);
        Assert.Equal("Área", pair.Kind);
    }
}
