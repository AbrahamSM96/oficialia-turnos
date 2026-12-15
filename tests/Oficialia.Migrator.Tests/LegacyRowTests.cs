using Oficialia.Migrator.Legacy;

namespace Oficialia.Migrator.Tests;

public sealed class LegacyRowTests
{
    // Each column answers with its own name, so a property wired to the wrong one shows up.
    [Fact]
    public void Access_columns_reach_their_properties()
    {
        var row = LegacyRow.FromColumns(5, column => column);

        Assert.Equal(5, row.RowNumber);
        Assert.Equal("Folio", row.Folio);
        Assert.Equal("UA Envía", row.UaEnvia);
        Assert.Equal("Área", row.Area);
        Assert.Equal("Area envía", row.AreaEnvia);
        Assert.Equal("Area remitido", row.AreaRemitido);
        Assert.Equal("Hipervinculo", row.Hipervinculo);
        Assert.Equal("Link a volante", row.LinkAVolante);
    }
}
