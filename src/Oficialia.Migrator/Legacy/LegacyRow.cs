namespace Oficialia.Migrator.Legacy;

// One row of the Access table "Principal", exactly as exported: every value is raw
// text (empty string when the cell was empty). Nothing is cleaned here; cleaning
// happens in the rules under Cleaning/Rules. Only the columns the migration uses
// are listed.
//
// "init" properties can only be set when the object is created, so a LegacyRow
// cannot be changed by accident later.
public sealed class LegacyRow
{
    // 1-based position in the Access table. Access had no usable key ("Id" is always 0),
    // so this is how the report points back to a row.
    public int RowNumber { get; init; }

    public string Folio { get; init; } = "";
    public string Turno { get; init; } = "";

    // Sender ("remitente").
    public string Paterno { get; init; } = "";
    public string Materno { get; init; } = "";
    public string Nombre { get; init; } = "";
    public string CargoEnvia { get; init; } = "";
    public string UaEnvia { get; init; } = "";
    public string AreaEnvia { get; init; } = "";
    public string Telefono { get; init; } = "";

    // The document.
    public string NumDocumento { get; init; } = "";
    public string FechaDocumento { get; init; } = "";
    public string FechaRecibido { get; init; } = "";
    public string FechaTurnado { get; init; } = "";
    public string ResumenAsunto { get; init; } = "";
    public string InformacionComplementaria { get; init; } = "";
    public string TipoAsunto { get; init; } = "";
    public string Anexos { get; init; } = "";

    // Catalog ids stored as text.
    public string Prioridad { get; init; } = "";
    public string Destinatario { get; init; } = "";
    public string Region { get; init; } = "";
    public string Municipio { get; init; } = "";
    public string Sector { get; init; } = "";
    public string Area { get; init; } = "";          // TIPO_SOL id (request type)
    public string Especificar { get; init; } = "";
    public string Localidad { get; init; } = "";

    // Assignment ("turnado").
    public string RemitidoA { get; init; } = "";
    public string AreaRemitido { get; init; } = "";
    public string Instruccion { get; init; } = "";

    // Scanned files (Access hyperlink format "display#address#").
    public string Hipervinculo { get; init; } = "";
    public string LinkAVolante { get; init; } = "";

    // Response-tracking fields: out of scope in the new system (user decision), but
    // the few filled values are preserved in additional_info so nothing is lost.
    public string FechaLim { get; init; } = "";
    public string QuienRecibe { get; init; } = "";
    public string FechaDeEntrega { get; init; } = "";
    public string EntregoRespuesta { get; init; } = "";
    public string Recibe { get; init; } = "";
}
