using System.Text;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Exports statutory Social Insurance (NOSI), Income Tax & Martyrs Fund, and Generic Bank Payroll Payment Files
/// in formula-safe CSV (UTF-8 BOM), Excel (.xlsx via ClosedXML), and printable PDF (via QuestPDF).
/// </summary>
public sealed class StatutoryAndBankExportService(HrmsDbContext db)
{
    public static (byte[] Bytes, string ContentType, string FileName) ExportSocialInsurance(
        SocialInsuranceReportDto report,
        string format
    )
    {
        var headers = new[]
        {
            "EmployeeCode", "EmployeeName", "NationalId", "SocialInsuranceNumber",
            "SubjectToSI", "InsurableWage", "EmployeeShare11%", "EmployerShare18.75%",
            "TotalContribution29.75%", "MissingComplianceId"
        };
        var rows = report.Rows.Select(r => new[]
        {
            r.EmployeeCode,
            r.EmployeeName,
            r.NationalId ?? "",
            r.SocialInsuranceNumber ?? "",
            r.IsSubjectToSocialInsurance ? "Yes" : "No",
            r.InsurableWage?.ToString("0.00") ?? "",
            r.EmployeeShare11Pct?.ToString("0.00") ?? "",
            r.EmployerShare1875Pct?.ToString("0.00") ?? "",
            r.TotalContribution2975Pct?.ToString("0.00") ?? "",
            r.MissingComplianceId ? "MISSING_ID" : "OK",
        }).ToList();

        var baseName = $"social-insurance-nosi-{report.RunNumber}";
        return format.ToLowerInvariant() switch
        {
            "xlsx" => (BuildXlsx("NOSI Social Insurance", headers, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx"),
            "pdf" => (BuildPdf($"Social Insurance (NOSI) Report — {report.PeriodName} ({report.RunNumber})", headers, rows,
                $"Total Insurable: {report.TotalInsurableWages:N2} EGP | Emp (11%): {report.TotalEmployeeShare:N2} EGP | Empr (18.75%): {report.TotalEmployerShare:N2} EGP | Total: {report.TotalContribution:N2} EGP | Variance: {report.ReconciliationVariance:N2}"),
                "application/pdf", $"{baseName}.pdf"),
            _ => (BuildCsv(headers, rows), "text/csv; charset=utf-8", $"{baseName}.csv"),
        };
    }

    public static (byte[] Bytes, string ContentType, string FileName) ExportIncomeTax(
        IncomeTaxReportDto report,
        string format
    )
    {
        var headers = new[]
        {
            "EmployeeCode", "EmployeeName", "NationalId", "TaxId",
            "GrossEarnings", "AnnualTaxableIncome", "IncomeTaxWithholding",
            "MartyrsFund", "NetPayable", "MissingTaxId"
        };
        var rows = report.Rows.Select(r => new[]
        {
            r.EmployeeCode,
            r.EmployeeName,
            r.NationalId ?? "",
            r.TaxId ?? "",
            r.GrossEarnings?.ToString("0.00") ?? "",
            r.AnnualTaxableIncome?.ToString("0.00") ?? "",
            r.IncomeTaxWithholding?.ToString("0.00") ?? "",
            r.MartyrsFund?.ToString("0.00") ?? "",
            r.NetPayable?.ToString("0.00") ?? "",
            r.MissingTaxId ? "MISSING_ID" : "OK",
        }).ToList();

        var baseName = $"income-tax-martyrs-{report.RunNumber}";
        return format.ToLowerInvariant() switch
        {
            "xlsx" => (BuildXlsx("Income Tax & Martyrs", headers, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx"),
            "pdf" => (BuildPdf($"Salary Income Tax & Martyrs Fund — {report.PeriodName} ({report.RunNumber})", headers, rows,
                $"Total Gross: {report.TotalGrossEarnings:N2} EGP | Income Tax: {report.TotalIncomeTaxWithholding:N2} EGP | Martyrs Fund: {report.TotalMartyrsFund:N2} EGP | Net: {report.TotalNetPayable:N2} EGP | Variance: {report.ReconciliationVariance:N2}"),
                "application/pdf", $"{baseName}.pdf"),
            _ => (BuildCsv(headers, rows), "text/csv; charset=utf-8", $"{baseName}.csv"),
        };
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)?> ExportBankPaymentBatchAsync(
        Guid batchId,
        Guid tenantId,
        string format,
        CancellationToken ct = default
    )
    {
        var batch = await db.PayrollBankPaymentBatches
            .Include(b => b.PayrollRun)
            .Include(b => b.Items.Where(i => !i.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == batchId && b.TenantId == tenantId && !b.IsDeleted, ct);
        if (batch is null) return null;

        var staffIds = batch.Items.Select(i => i.StaffMemberId).ToList();
        var personalMap = (await db.StaffPersonalRecords
            .Where(p => p.TenantId == tenantId && !p.IsDeleted && staffIds.Contains(p.StaffMemberId))
            .AsNoTracking()
            .ToListAsync(ct))
            .ToDictionary(p => p.StaffMemberId);

        var headers = new[]
        {
            "BatchNumber", "PayrollRun", "EmployeeCode", "EmployeeName", "AccountHolderName",
            "PaymentChannel", "BankName", "BankBranchCode", "AccountNumber", "IBAN",
            "NetPayable", "Currency", "ValidationStatus", "Notes"
        };

        var rows = batch.Items
            .Where(i => i.ValidationStatus == BankPaymentItemValidationStatus.Eligible)
            .OrderBy(i => i.EmployeeCode)
            .Select(i =>
            {
                personalMap.TryGetValue(i.StaffMemberId, out var pr);
                return new[]
                {
                    batch.BatchNumber,
                    batch.PayrollRun?.RunNumber ?? "",
                    i.EmployeeCode,
                    i.EmployeeName,
                    pr?.BankAccountHolderName ?? i.EmployeeName,
                    i.PaymentChannel.ToString(),
                    pr?.BankName ?? "",
                    pr?.BankBranchCode ?? "",
                    pr?.BankAccountNumber ?? "",
                    pr?.Iban ?? "",
                    i.NetPayableAmount.ToString("0.00"),
                    i.Currency,
                    i.ValidationStatus.ToString(),
                    "Generic format — map to your bank template",
                };
            })
            .ToList();

        batch.DownloadCount++;
        batch.LastDownloadedAtUtc = DateTimeOffset.UtcNow;
        if (batch.Status == BankPaymentBatchStatus.Generated)
            batch.Status = BankPaymentBatchStatus.Downloaded;
        await db.SaveChangesAsync(ct);

        var baseName = $"generic-bank-payroll-{batch.BatchNumber}";
        return format.Equals("xlsx", StringComparison.OrdinalIgnoreCase)
            ? (BuildXlsx("Generic Payroll Payment", headers, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx")
            : (BuildCsv(headers, rows), "text/csv; charset=utf-8", $"{baseName}.csv");
    }

    private static byte[] BuildCsv(string[] headers, List<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', headers.Select(Escape)));
        foreach (var row in rows)
            sb.AppendLine(string.Join(',', row.Select(Escape)));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Escape(string? val)
    {
        var safe = CsvFormulaGuard.Neutralize(val ?? string.Empty);
        if (safe.Contains(',') || safe.Contains('"') || safe.Contains('\n'))
            return $"\"{safe.Replace("\"", "\"\"")}\"";
        return safe;
    }

    private static byte[] BuildXlsx(string sheetName, string[] headers, List<string[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName[..Math.Min(31, sheetName.Length)]);
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#181A1F");
            cell.Style.Font.FontColor = XLColor.FromHtml("#C6FF00");
        }
        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < rows[r].Length; c++)
                ws.Cell(r + 2, c + 1).Value = CsvFormulaGuard.Neutralize(rows[r][c] ?? "");
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static byte[] BuildPdf(string title, string[] headers, List<string[]> rows, string footer)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontSize(8));
                page.Header().PaddingBottom(8).Text(title).SemiBold().FontSize(13);
                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        foreach (var _ in headers) cols.RelativeColumn();
                    });
                    table.Header(h =>
                    {
                        foreach (var hd in headers)
                            h.Cell().Background("#181A1F").Padding(4).Text(hd).FontColor("#C6FF00").SemiBold();
                    });
                    foreach (var row in rows)
                    {
                        foreach (var cell in row)
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(cell ?? "");
                    }
                });
                page.Footer().PaddingTop(8).Text(footer).FontSize(8).FontColor(Colors.Grey.Darken2);
            });
        }).GeneratePdf();
    }
}
