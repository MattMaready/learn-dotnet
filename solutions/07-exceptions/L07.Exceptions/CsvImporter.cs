using System.Globalization;

namespace L07.Exceptions;

public sealed record ProductRow(string Sku, string Name, decimal Price, int Stock);

public sealed record RowError(int LineNumber, string Message);

public sealed record ImportResult(IReadOnlyList<ProductRow> Rows, IReadOnlyList<RowError> Errors);

// Exercise 1: collect row-level errors instead of failing on the first bad row.
// Only "can't open the file" is exceptional; bad rows are expected and returned as data.
public static class CsvImporter
{
    public static async Task<ImportResult> ImportAsync(string path, CancellationToken ct = default)
    {
        // FileNotFoundException / UnauthorizedAccessException propagate to the caller.
        using var reader = new StreamReader(path);
        return await ImportAsync(reader, ct);
    }

    public static async Task<ImportResult> ImportAsync(TextReader reader, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var rows = new List<ProductRow>();
        var errors = new List<RowError>();
        int lineNumber = 0;

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNumber++;
            if (lineNumber == 1 || string.IsNullOrWhiteSpace(line)) continue;   // header / blank

            var fields = line.Split(',');
            if (fields.Length != 4)
            {
                errors.Add(new RowError(lineNumber, $"Expected 4 fields but found {fields.Length}"));
                continue;
            }

            if (!decimal.TryParse(fields[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price < 0)
            {
                errors.Add(new RowError(lineNumber, $"Invalid price '{fields[2]}'"));
                continue;
            }

            if (!int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var stock))
            {
                errors.Add(new RowError(lineNumber, $"Invalid stock '{fields[3]}'"));
                continue;
            }

            rows.Add(new ProductRow(fields[0].Trim(), fields[1].Trim(), price, stock));
        }

        return new ImportResult(rows, errors);
    }
}
