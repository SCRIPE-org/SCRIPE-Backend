using System.Globalization;
using System.Text;
using Core.Application.Abstractions;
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
            csv.WriteField(row.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
            csv.WriteField(row.EventType);
            csv.WriteField(row.HttpMethod ?? "");
            csv.WriteField(row.Endpoint ?? "");
            csv.WriteField(row.EntityType ?? "");
            csv.WriteField(row.EntityId ?? "");
            csv.WriteField(row.Username ?? "");
            csv.WriteField(row.IsAdmin ? "Yes" : "No");
            csv.WriteField(row.IpAddress ?? "");
            csv.WriteField(row.IsSuccess ? "Success" : "Failed");
            csv.WriteField(row.ErrorMessage ?? "");
            csv.NextRecord();
        }

        writer.Flush();
        return Task.FromResult(ms.ToArray());
    }
}
