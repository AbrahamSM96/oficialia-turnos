using System.Text;

namespace Oficialia.Migrator.Legacy;

// Minimal CSV reader/writer (RFC 4180), enough for mdb-export output and our reports:
//   * fields separated by commas
//   * a field in double quotes may contain commas, line breaks and "" (an escaped quote)
public static class Csv
{
    // Reads all records. The first record is the header.
    public static async Task<List<string[]>> ReadAllAsync(TextReader reader, CancellationToken ct)
    {
        var text = await reader.ReadToEndAsync(ct);
        var records = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');   // "" inside quotes = one literal quote
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n' || c == '\r')
            {
                // End of record (handles both \n and \r\n line endings).
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                fields.Add(field.ToString());
                field.Clear();
                records.Add([.. fields]);
                fields.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add([.. fields]);
        }

        return records;
    }

    // Writes a header and rows. UTF-8 with BOM so Excel opens accents correctly.
    public static async Task WriteAsync(string path, string[] header, IEnumerable<object?[]> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', header.Select(Escape)));
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(',', row.Select(v => Escape(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)))));
        }

        await File.WriteAllTextAsync(path, sb.ToString(), new UTF8Encoding(true));
    }

    // Quotes a value only when needed (it contains a comma, quote or line break).
    private static string Escape(string? value)
    {
        value ??= "";
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }
}
