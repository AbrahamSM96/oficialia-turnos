using System.Globalization;

namespace Oficialia.Migrator.Cleaning.Rules;

// Access stored catalog references as text ids without validation ("47" = PACHUCA).
// Because V002 seeded the catalogs with the same ids, mapping is direct; ids that do
// not exist in the new catalog are logged and left empty.
public sealed class CatalogIdsRule(KnownCatalogIds known) : ICleaningRule
{
    // SECTOR id 14 was the placeholder "." and was not seeded.
    private const int SectorPlaceholderId = 14;

    public void Apply(RowContext row)
    {
        var draft = row.Draft;
        var raw = row.Raw;

        draft.PriorityId = Map(row, "priority", "Prioridad", raw.Prioridad);
        draft.RecipientId = Map(row, "recipient", "Destinatario", raw.Destinatario);
        draft.RegionId = Map(row, "region", "Región", raw.Region);
        draft.MunicipalityId = Map(row, "municipality", "Municipio", raw.Municipio);
        draft.RequestTypeId = Map(row, "request_type", "Área (tipo de solicitud)", raw.Area);

        if (Text.Clean(raw.Sector) == SectorPlaceholderId.ToString(CultureInfo.InvariantCulture))
        {
            row.Info("catalog.sector_placeholder", "Sector '.' (sin dato) se dejó vacío.");
        }
        else
        {
            draft.SectorId = Map(row, "sector", "Sector", raw.Sector);
        }
    }

    // Returns the id when valid; null when empty (normal) or unknown (flagged).
    private int? Map(RowContext row, string table, string legacyColumn, string rawValue)
    {
        var text = Text.Clean(rawValue);
        if (text is null)
        {
            return null;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && known.Contains(table, id))
        {
            return id;
        }

        row.Review($"catalog.unknown_{table}", $"{legacyColumn} '{text}' no existe en el catálogo; se dejó vacío.");
        return null;
    }
}
