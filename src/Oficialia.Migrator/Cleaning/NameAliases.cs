namespace Oficialia.Migrator.Cleaning;

// Names that were typed in different ways and must become one.
// Accent, case and spacing differences ("Juridicos" vs "Jurídicos") are merged
// automatically by Text.Key; these lists are only for differences in the letters or
// words themselves. Typos are merged here; anything that changes meaning (an
// abbreviation, a different program name) is confirmed by the user first.
//
// Add entries after the user reviews reports/names-review.csv.
public static class NameAliases
{
    // Internal areas (legacy "Remitido a" / "Area remitido").
    private static readonly Dictionary<string, string> Units = Build(new()
    {
        // User decision 2026-12-14: keep "Jurídicos".
        ["Unidad de Asunto Jurídicos"] = "Unidad de Asuntos Jurídicos",
        // User decisions 2026-12-14 (names-review): same area, different wording.
        ["UAJ"] = "Unidad de Asuntos Jurídicos",
        ["Apoyo para el Bienestar de las Niñas y Niños Hijos de Madres Trabajadoras"] =
            "Apoyo a Niñas y Niños Hijos de Madres Trabajadoras",
        ["Programa de Pensión para el Bienestar de las Personas con Discapacidad Permanente"] =
            "Pensión para el Bienestar de las Personas con Discapacidad Permanente",
        ["Pensión Mujeres Bienestar"] = "Pensión para el Bienestar de las Mujeres Adultas Mayores",
        // Typos.
        ["Despacho de la Delgación"] = "Despacho de la Delegación",
        ["La Esuela es Nuestra"] = "La Escuela es Nuestra",
        ["Recursos Materales"] = "Recursos Materiales",
        ["Pensión para el Bienestar de las Personas de las Personas con Discapacidad Permanente"] =
            "Pensión para el Bienestar de las Personas con Discapacidad Permanente",
    });

    // External entities (legacy "UA Envía").
    private static readonly Dictionary<string, string> Entities = Build(new()
    {
        // Typos.
        ["Unidad de Abogado General y Comisionado para la Transparencia"] =
            "Unidad del Abogado General y Comisionado para la Transparencia",
        ["Unidad del Abogado General y Comisonado para la Transparencia"] =
            "Unidad del Abogado General y Comisionado para la Transparencia",
        ["Unidad de del Abogado General y Comisionado para la Transparencia"] =
            "Unidad del Abogado General y Comisionado para la Transparencia",
    });

    public static string Unit(string name) => Units.TryGetValue(Text.Key(name), out var canonical) ? canonical : name;

    public static string Entity(string name) => Entities.TryGetValue(Text.Key(name), out var canonical) ? canonical : name;

    // Looks variants up by Text.Key so accents/case in the variant do not matter.
    private static Dictionary<string, string> Build(Dictionary<string, string> aliases) =>
        aliases.ToDictionary(pair => Text.Key(pair.Key), pair => pair.Value);
}
