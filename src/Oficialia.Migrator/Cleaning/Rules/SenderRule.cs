namespace Oficialia.Migrator.Cleaning.Rules;

// Copies the sender columns into a SenderDraft. Repeated senders across rows are
// merged later by MigrationPlanner (this rule only sees one row at a time).
public sealed class SenderRule : ICleaningRule
{
    public void Apply(RowContext row)
    {
        var raw = row.Raw;
        var sender = new SenderDraft
        {
            PaternalSurname = Text.Clean(raw.Paterno),
            MaternalSurname = Text.Clean(raw.Materno),
            FirstName = Text.Clean(raw.Nombre),
            Position = Text.Clean(raw.CargoEnvia),
            Area = Text.Clean(raw.AreaEnvia),
            Phone = Text.Clean(raw.Telefono),
            EntityName = Text.Clean(raw.UaEnvia) is { } entity ? NameAliases.Entity(entity) : null,
        };

        if (sender.PaternalSurname is null && sender.MaternalSurname is null && sender.FirstName is null)
        {
            row.Review("sender.missing", "Sin nombre de remitente.");
            return;
        }

        if (sender.FirstName is null)
        {
            row.Review("sender.no_first_name", "Remitente sin nombre de pila (solo apellidos).");
        }

        row.Draft.Sender = sender;
    }
}
