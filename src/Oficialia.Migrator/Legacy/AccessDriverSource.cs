using System.Data.OleDb;
using System.Globalization;
using System.Runtime.Versioning;

namespace Oficialia.Migrator.Legacy;

// Reads the Access file on Windows with the driver installed by Microsoft Access ("ACE").
// Gives exactly the same raw text as MdbExportSource, so the cleaning rules do not know
// which one was used. The file is opened read-only: the original is never modified.
[SupportedOSPlatform("windows")]
public sealed class AccessDriverSource(string accdbPath) : ILegacySource
{
    // Same date format MdbExportSource asks mdb-export for (DatesRule expects it).
    private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

    public async Task<IReadOnlyList<LegacyRow>> ReadRowsAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(accdbPath))
        {
            throw new FileNotFoundException("Access file not found.", accdbPath);
        }

        var settings = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.16.0",
            DataSource = Path.GetFullPath(accdbPath),
        };
        settings["Mode"] = "Read";

        await using var connection = new OleDbConnection(settings.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new OleDbCommand("SELECT * FROM [Principal]", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var rows = new List<LegacyRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(LegacyRow.FromColumns(rows.Count + 1, column => ToText(reader[column])));
        }

        return rows;
    }

    // Database value -> the text mdb-export would print ("" for an empty cell).
    public static string ToText(object value) => value switch
    {
        DBNull => "",
        DateTime date => date.ToString(DateFormat, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };
}
