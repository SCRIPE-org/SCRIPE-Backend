using System.Globalization;
using System.Text;
using Core.Application.DataExchange;
using CsvHelper;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Centralized CsvHelper streaming writer for CSV and TSV outputs.
/// Emits a UTF-8 BOM (<c>\uFEFF</c>) for Excel compatibility, enforces RFC 4180 quoting on all fields,
/// and applies <see cref="CsvFormulaGuard.Neutralize"/> to every header and cell value.
/// </summary>
public static class ScripeCsvWriter
{
    public const int DefaultMaxRows = 50_000;

    /// <summary>
    /// Streams delimited rows asynchronously to <paramref name="output"/> using UTF-8 BOM and RFC 4180 quoting.
    /// </summary>
    public static async Task WriteAsync(
        Stream output,
        string delimiter,
        IReadOnlyList<string> headers,
        IReadOnlyList<string> keys,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        int maxRows = DefaultMaxRows,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(rows);

        if (delimiter is not ("," or "\t"))
            throw new ArgumentException("Expected comma or tab.", nameof(delimiter));

        if (headers.Count != keys.Count)
        {
            throw new ArgumentException(
                "Header count must match column key count.",
                nameof(headers)
            );
        }

        await output.WriteAsync(Encoding.UTF8.GetPreamble(), ct);
        if (headers.Count == 0)
        {
            // Reports without a primary section still emit the empty header line.
            await output.WriteAsync("\r\n"u8.ToArray(), ct);
            return;
        }

        await using var sw = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
        await using var csv = CsvWriter.Create(
            sw,
            new CsvWriterOptions
            {
                Separator = delimiter[0],
                Quoting = CsvQuoting.Always,
                HasHeader = false,
                NewLine = "\r\n",
                FormatProvider = CultureInfo.InvariantCulture,
            },
            leaveOpen: true
        );

        foreach (var header in headers)
        {
            csv.WriteField(CsvFormulaGuard.Neutralize(header));
        }

        await csv.EndRecordAsync(ct);

        var count = 0;
        await foreach (var row in rows.WithCancellation(ct))
        {
            ct.ThrowIfCancellationRequested();
            count++;
            if (count > maxRows)
            {
                break;
            }

            foreach (var key in keys)
            {
                row.TryGetValue(key, out var value);
                csv.WriteField(CsvFormulaGuard.Neutralize(value));
            }

            await csv.EndRecordAsync(ct);
        }

        await csv.FlushAsync(ct);
    }

    /// <summary>
    /// Writes a bounded in-memory dataset as UTF-8 BOM CSV or TSV bytes.
    /// </summary>
    public static async Task<byte[]> WriteBytesAsync(
        string delimiter,
        IReadOnlyList<string> headers,
        IReadOnlyList<string> keys,
        IEnumerable<IReadOnlyDictionary<string, string?>> rows,
        int maxRows = DefaultMaxRows,
        CancellationToken ct = default
    )
    {
        using var ms = new MemoryStream();
        await WriteAsync(ms, delimiter, headers, keys, ToAsyncEnumerable(rows, ct), maxRows, ct);
        return ms.ToArray();
    }

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ToAsyncEnumerable(
        IEnumerable<IReadOnlyDictionary<string, string?>> rows,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
    )
    {
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            yield return row;
        }

        await Task.CompletedTask;
    }
}
