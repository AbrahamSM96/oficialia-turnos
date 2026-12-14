using System.Diagnostics;

namespace Oficialia.Migrator.Legacy;

// Reads the Access file with the "mdb-export" tool from mdbtools (install on macOS
// with: brew install mdbtools). It works on macOS/Linux without Microsoft Access.
// The CSV is streamed straight from the tool into memory: no export file with
// personal data is ever written to disk.
public sealed class MdbExportSource(string accdbPath) : ILegacySource
{
    public async Task<IReadOnlyList<LegacyRow>> ReadRowsAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(accdbPath))
        {
            throw new FileNotFoundException("Access file not found.", accdbPath);
        }

        // -D / -T force ISO dates. The default would be "01/08/26", which is ambiguous.
        var startInfo = new ProcessStartInfo("mdb-export")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var arg in new[] { "-D", "%Y-%m-%d", "-T", "%Y-%m-%d %H:%M:%S", accdbPath, "Principal" })
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start mdb-export. Is mdbtools installed?");

        var records = await Csv.ReadAllAsync(process.StandardOutput, cancellationToken);
        var rows = new List<LegacyRow>();
        if (records.Count > 0)
        {
            // Column name -> position, taken from the header (first record).
            var header = records[0];
            var index = new Dictionary<string, int>();
            for (var i = 0; i < header.Length; i++)
            {
                index[header[i]] = i;
            }

            foreach (var record in records.Skip(1))
            {
                // Local function: reads one column of this record by its Access name.
                string Get(string column) =>
                    index.TryGetValue(column, out var i) ? (i < record.Length ? record[i] : "")
                    : throw new InvalidOperationException($"Column '{column}' not found in Principal.");

                rows.Add(new LegacyRow
                {
                    RowNumber = rows.Count + 1,
                    Folio = Get("Folio"),
                    Turno = Get("Turno"),
                    Paterno = Get("Paterno"),
                    Materno = Get("Materno"),
                    Nombre = Get("Nombre"),
                    CargoEnvia = Get("Cargo envía"),
                    UaEnvia = Get("UA Envía"),
                    AreaEnvia = Get("Area envía"),
                    Telefono = Get("Teléfono"),
                    NumDocumento = Get("Num Documento"),
                    FechaDocumento = Get("Fecha Documento"),
                    FechaRecibido = Get("Fecha Recibido"),
                    FechaTurnado = Get("Fecha turnado"),
                    ResumenAsunto = Get("Resumen asunto"),
                    InformacionComplementaria = Get("Informacion Complementaria"),
                    TipoAsunto = Get("Tipo asunto"),
                    Anexos = Get("Anexos"),
                    Prioridad = Get("Prioridad"),
                    Destinatario = Get("Destinatario"),
                    Region = Get("Región"),
                    Municipio = Get("Municipio"),
                    Sector = Get("Sector"),
                    Area = Get("Área"),
                    Especificar = Get("Especificar"),
                    Localidad = Get("Localidad"),
                    RemitidoA = Get("Remitido a"),
                    AreaRemitido = Get("Area remitido"),
                    Instruccion = Get("Instrucción"),
                    Hipervinculo = Get("Hipervinculo"),
                    LinkAVolante = Get("Link a volante"),
                    FechaLim = Get("Fecha Lim"),
                    QuienRecibe = Get("Quíen Recibe"),
                    FechaDeEntrega = Get("Fecha de Entrega"),
                    EntregoRespuesta = Get("Entregó Respuesta"),
                    Recibe = Get("Recibe"),
                });
            }
        }

        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync(cancellationToken);
            throw new InvalidOperationException($"mdb-export failed ({process.ExitCode}): {error}");
        }

        return rows;
    }
}
