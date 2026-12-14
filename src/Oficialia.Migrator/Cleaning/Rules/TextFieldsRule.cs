namespace Oficialia.Migrator.Cleaning.Rules;

// Copies the plain text fields, and preserves legacy columns that have no column of
// their own in the new schema by appending them to additional_info:
//   * "Tipo asunto" (60 rows)
//   * response-tracking fields, out of scope by user decision (a handful of rows)
public sealed class TextFieldsRule : ICleaningRule
{
    public void Apply(RowContext row)
    {
        var raw = row.Raw;
        var draft = row.Draft;

        draft.DocumentNumber = Text.Clean(raw.NumDocumento);
        draft.Summary = Text.Clean(raw.ResumenAsunto);
        draft.Locality = Text.Clean(raw.Localidad);
        draft.RequestTypeDetail = Text.Clean(raw.Especificar);

        AddLine(draft, null, raw.InformacionComplementaria);
        AddLine(draft, "Tipo de asunto", raw.TipoAsunto);

        var preserved = 0;
        preserved += AddLine(draft, "Fecha límite", raw.FechaLim);
        preserved += AddLine(draft, "Quién recibe", raw.QuienRecibe);
        preserved += AddLine(draft, "Fecha de entrega", raw.FechaDeEntrega);
        preserved += AddLine(draft, "Entregó respuesta", raw.EntregoRespuesta);
        preserved += AddLine(draft, "Recibe", raw.Recibe);
        if (preserved > 0)
        {
            row.Info("text.tracking_preserved", "Datos de seguimiento (sin uso en el sistema nuevo) se guardaron en información complementaria.");
        }

        if (draft.Summary is null)
        {
            row.Review("text.summary_missing", "Sin resumen del asunto.");
        }
    }

    // Adds "Label: value" (or just the value) when there is something; returns 1 if added.
    private static int AddLine(DocumentDraft draft, string? label, string raw)
    {
        var value = Text.Clean(raw);
        if (value is null)
        {
            return 0;
        }

        draft.AdditionalInfo.Add(label is null ? value : $"{label}: {value}");
        return 1;
    }
}
