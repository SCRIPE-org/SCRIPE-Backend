using System.Globalization;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.DTOs;
using CsvHelper;
using CsvHelper.Configuration;

namespace Core.Infrastructure.Services.Export;

/// <summary>
/// Generates professional CSV exports using CsvHelper.
/// RFC 4180 compliant with UTF-8 BOM for Excel compatibility.
/// </summary>
public sealed class CsvExportService
{
    public Task<byte[]> GenerateCsvAsync(AuditExportData data, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        // Write UTF-8 BOM for Excel compatibility
        ms.Write(Encoding.UTF8.GetPreamble());

        using var writer = new StreamWriter(ms, new UTF8Encoding(false), leaveOpen: true);
        using var csv = new CsvWriter(
            writer,
            new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                ShouldQuote = args => true, // Always quote for safety
            }
        );

        // Header
        csv.WriteField("Timestamp");
        csv.WriteField("EventType");
        csv.WriteField("HttpMethod");
        csv.WriteField("Endpoint");
        csv.WriteField("EntityType");
        csv.WriteField("EntityId");
        csv.WriteField("Username");
        csv.WriteField("IsAdmin");
        csv.WriteField("IpAddress");
        csv.WriteField("Status");
        csv.WriteField("ErrorMessage");
        csv.NextRecord();

        // Data rows
        foreach (var row in data.Rows)
        {
            ct.ThrowIfCancellationRequested();
            csv.WriteField(
                CsvFormulaGuard.Neutralize(row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"))
            );
            csv.WriteField(CsvFormulaGuard.Neutralize(row.EventType));
            csv.WriteField(CsvFormulaGuard.Neutralize(row.HttpMethod));
            csv.WriteField(CsvFormulaGuard.Neutralize(row.Endpoint));
            csv.WriteField(CsvFormulaGuard.Neutralize(row.EntityType));
            csv.WriteField(CsvFormulaGuard.Neutralize(row.EntityId));
            csv.WriteField(CsvFormulaGuard.Neutralize(row.Username));
            csv.WriteField(row.IsAdmin ? "Yes" : "No");
            csv.WriteField(CsvFormulaGuard.Neutralize(row.IpAddress));
            csv.WriteField(row.IsSuccess ? "Success" : "Failed");
            csv.WriteField(CsvFormulaGuard.Neutralize(row.ErrorMessage));
            csv.NextRecord();
        }

        writer.Flush();
        return Task.FromResult(ms.ToArray());
    }
}
