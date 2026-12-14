namespace Oficialia.Migrator.Cleaning.Rules;

// Builds the list of areas the document was assigned ("turnado") to.
// "Remitido a" often holds several areas separated by "/", e.g.
// "Unidad de Asuntos Jurídicos / Despacho de la Delegación"; each becomes its own
// document_assignment row. "Area remitido" is mostly "*" but adds an area sometimes.
public sealed class AssignmentRule : ICleaningRule
{
    public void Apply(RowContext row)
    {
        var draft = row.Draft;
        var seen = new HashSet<string>();

        foreach (var field in new[] { row.Raw.RemitidoA, row.Raw.AreaRemitido })
        {
            // Check the WHOLE field first: the placeholder "S/D" contains a "/" and would
            // otherwise be split into two fake areas "S" and "D".
            var cleaned = Text.Clean(field);
            if (cleaned is null)
            {
                continue;
            }

            foreach (var part in cleaned.Split('/'))
            {
                var name = Text.Clean(part);
                if (name is null)
                {
                    continue;
                }

                name = NameAliases.Unit(name);

                // HashSet.Add returns false if the key was already there: skips the same
                // area appearing in both columns or twice in one.
                if (seen.Add(Text.Key(name)))
                {
                    draft.Units.Add(name);
                }
            }
        }

        if (draft.Units.Count == 0)
        {
            row.Review("assignment.missing", "Sin área a la que se turnó.");
        }

        draft.Instruction = Text.Clean(row.Raw.Instruccion);
    }
}
