using System.Text;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Statutory;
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

    public static (byte[] Bytes, string ContentType, string FileName) ExportNosiForm2(
        NosiForm2ReportDto report,
        string format
    )
    {
        var headers = new[]
        {
            "EmployeeCode", "EmployeeName", "NationalId", "SocialInsuranceNumber",
            "HireDate", "SubjectToSI", "ReferenceMonthlySalary", "InsurableWage",
            "AnnualEmployeeShare11%", "AnnualEmployerShare18.75%", "MissingComplianceId", "Notes"
        };
        var rows = report.Rows.Select(r => new[]
        {
            r.EmployeeCode,
            r.EmployeeName,
            r.NationalId ?? "",
            r.SocialInsuranceNumber ?? "",
            r.HireDate.ToString("yyyy-MM-dd"),
            r.IsSubjectToSocialInsurance ? "Yes" : "No",
            r.ReferenceMonthlySalary?.ToString("0.00") ?? "",
            r.InsurableWage?.ToString("0.00") ?? "",
            r.AnnualEmployeeShare?.ToString("0.00") ?? "",
            r.AnnualEmployerShare?.ToString("0.00") ?? "",
            r.MissingComplianceId ? "MISSING_ID" : "OK",
            "Working prep sheet — verify against NOSI portal",
        }).ToList();

        var baseName = $"nosi-form2-working-sheet-{report.Year}";
        return format.ToLowerInvariant() switch
        {
            "xlsx" => (BuildXlsx($"NOSI Form 2 {report.Year}", headers, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx"),
            "pdf" => (BuildPdf($"NOSI Form 2 (Annual Social Insurance Roster — Working Prep Sheet) {report.Year}", headers, rows,
                $"Insured: {report.TotalInsuredCount} | Annual Emp: {report.TotalAnnualEmployeeShare:N2} EGP | Annual Empr: {report.TotalAnnualEmployerShare:N2} EGP | {report.FilingDisclaimer}"),
                "application/pdf", $"{baseName}.pdf"),
            _ => (BuildCsv(headers, rows), "text/csv; charset=utf-8", $"{baseName}.csv"),
        };
    }

    public static (byte[] Bytes, string ContentType, string FileName) ExportEtaQuarterly(
        EtaQuarterlyReportDto report,
        string format
    )
    {
        var headers = new[]
        {
            "EmployeeCode", "EmployeeName", "NationalId", "TaxId",
            "QuarterlyGrossEarnings", "QuarterlyTaxWithheld", "QuarterlyMartyrsFund",
            "QuarterlyNetPayable", "RunsIncluded", "MissingTaxId", "Notes"
        };
        var rows = report.Rows.Select(r => new[]
        {
            r.EmployeeCode,
            r.EmployeeName,
            r.NationalId ?? "",
            r.TaxId ?? "",
            r.QuarterlyGrossEarnings?.ToString("0.00") ?? "",
            r.QuarterlyTaxWithheld?.ToString("0.00") ?? "",
            r.QuarterlyMartyrsFund?.ToString("0.00") ?? "",
            r.QuarterlyNetPayable?.ToString("0.00") ?? "",
            r.RunsIncluded.ToString(),
            r.MissingTaxId ? "MISSING_ID" : "OK",
            "Working prep sheet — verify against ETA portal",
        }).ToList();

        var baseName = $"eta-form4-working-sheet-{report.Year}-Q{report.Quarter}";
        return format.ToLowerInvariant() switch
        {
            "xlsx" => (BuildXlsx($"ETA Form 4 Q{report.Quarter} {report.Year}", headers, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx"),
            "pdf" => (BuildPdf($"ETA Form 4 (Quarterly Salary Tax — Working Prep Sheet) {report.Year} Q{report.Quarter}", headers, rows,
                $"Runs: {report.FinalizedRunsCount} | Gross: {report.TotalGrossEarnings:N2} EGP | Tax: {report.TotalTaxWithheld:N2} EGP | Martyrs: {report.TotalMartyrsFund:N2} EGP | {report.FilingDisclaimer}"),
                "application/pdf", $"{baseName}.pdf"),
            _ => (BuildCsv(headers, rows), "text/csv; charset=utf-8", $"{baseName}.csv"),
        };
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)?> ExportEndOfServiceStatementPdfAsync(
        Guid settlementId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var s = await db.EndOfServiceSettlements
            .Include(x => x.StaffMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == settlementId && x.TenantId == tenantId && !x.IsDeleted, ct);
        if (s is null) return null;

        QuestPDF.Settings.License = LicenseType.Community;
        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10));
                page.Header().Column(col =>
                {
                    col.Item().Text("End-of-Service Settlement Statement").SemiBold().FontSize(16);
                    col.Item().Text($"Settlement Ref: {s.SettlementNumber} | Status: {s.Status}").FontSize(9).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingVertical(6).LineHorizontal(1).LineColor("#181A1F");
                });
                page.Content().Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text($"Employee: {s.StaffMember?.DisplayName} ({s.StaffMember?.EmployeeCode})").SemiBold();
                    col.Item().Text($"Job Title: {s.StaffMember?.JobTitle ?? "N/A"}");
                    col.Item().Text($"Hire Date: {s.HireDate:yyyy-MM-dd} | Termination Date: {s.TerminationDate:yyyy-MM-dd} | Service Years: {s.ServiceYears:N2}");
                    col.Item().Text($"Reason: {s.Reason}");
                    col.Item().PaddingTop(8).Table(t =>
                    {
                        t.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(2); });
                        void Row(string label, string val, bool bold = false)
                        {
                            var lbl = t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(label);
                            var amt = t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text(val);
                            if (bold) { lbl.SemiBold(); amt.SemiBold(); }
                        }
                        Row("Last Monthly Reference Salary", $"{s.LastMonthlySalary:N2} {s.Currency}");
                        Row("Service Gratuity", $"{s.GratuityAmount:N2} {s.Currency}");
                        Row($"Unused Leave Encashment ({s.UnusedLeaveDays:N1} days)", $"{s.LeaveEncashmentAmount:N2} {s.Currency}");
                        Row("Unpaid Wages / Final Period Earnings", $"{s.UnpaidWagesAmount:N2} {s.Currency}");
                        Row("Other Adjustments", $"{s.OtherAdjustments:N2} {s.Currency}");
                        Row("Less: Outstanding Advance Deduction", $"-{s.OutstandingAdvanceDeduction:N2} {s.Currency}");
                        Row("Less: Unapplied Penalty Deduction", $"-{s.UnappliedPenaltyDeduction:N2} {s.Currency}");
                        Row("NET SETTLEMENT AMOUNT", $"{s.NetSettlementAmount:N2} {s.Currency}", bold: true);
                    });
                    col.Item().PaddingTop(10).Text("Clearance Status").SemiBold();
                    col.Item().Text($"Custody Cleared: {(s.CustodyCleared ? "Yes" : "No")} (Unreturned items: {s.OutstandingCustodyCount}) | Finance: {(s.FinanceCleared ? "Yes" : "No")} | HR: {(s.HrCleared ? "Yes" : "No")} | Site Manager: {(s.SiteManagerCleared ? "Yes" : "No")}");
                    if (!string.IsNullOrWhiteSpace(s.ClearanceOverrideReason))
                        col.Item().Text($"Override Reason: {s.ClearanceOverrideReason}").Italic();
                    if (!string.IsNullOrWhiteSpace(s.CalculationNotes))
                        col.Item().PaddingTop(6).Text($"Calculation Notes: {s.CalculationNotes}").FontSize(9);
                });
                page.Footer().PaddingTop(8).Text(s.LegalDisclaimer).FontSize(7.5f).FontColor(Colors.Grey.Darken2);
            });
        }).GeneratePdf();

        return (bytes, "application/pdf", $"eosb-settlement-{s.SettlementNumber}.pdf");
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)?> ExportExperienceCertificatePdfAsync(
        Guid settlementId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var s = await db.EndOfServiceSettlements
            .Include(x => x.StaffMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == settlementId && x.TenantId == tenantId && !x.IsDeleted, ct);
        if (s is null) return null;

        QuestPDF.Settings.License = LicenseType.Community;
        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(48);
                page.DefaultTextStyle(x => x.FontSize(11));
                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("CERTIFICATE OF EMPLOYMENT & EXPERIENCE").SemiBold().FontSize(18);
                    col.Item().AlignCenter().Text($"Reference: {s.SettlementNumber} | Issued: {DateTime.UtcNow:yyyy-MM-dd}").FontSize(9).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingVertical(12).LineHorizontal(1.5f).LineColor("#181A1F");
                });
                page.Content().PaddingVertical(24).Column(col =>
                {
                    col.Spacing(14);
                    col.Item().Text("To Whom It May Concern,").SemiBold();
                    col.Item().Text(
                        $"This is to certify that {s.StaffMember?.DisplayName ?? "the employee"} "
                        + $"(Employee Code: {s.StaffMember?.EmployeeCode ?? "N/A"}) was employed with our organization "
                        + $"from {s.HireDate:yyyy-MM-dd} to {s.TerminationDate:yyyy-MM-dd} ({s.ServiceYears:N2} year(s) of service), "
                        + $"serving in the capacity of {s.StaffMember?.JobTitle ?? "Staff Member"}."
                    ).LineHeight(1.6f);
                    col.Item().Text(
                        "During their tenure, they carried out their assigned duties and responsibilities. "
                        + "This certificate is issued upon their request without any liability on the company."
                    ).LineHeight(1.6f);
                    col.Item().PaddingTop(48).Row(r =>
                    {
                        r.RelativeItem().Column(c =>
                        {
                            c.Item().LineHorizontal(0.8f);
                            c.Item().PaddingTop(4).Text("Human Resources Director").SemiBold().FontSize(10);
                        });
                        r.ConstantItem(60);
                        r.RelativeItem().Column(c =>
                        {
                            c.Item().LineHorizontal(0.8f);
                            c.Item().PaddingTop(4).Text("Company Stamp & Date").SemiBold().FontSize(10);
                        });
                    });
                });
                page.Footer().AlignCenter().Text("Generated by SCRIPE HRMS — Official signed & stamped copy required for external submission.").FontSize(8).FontColor(Colors.Grey.Darken2);
            });
        }).GeneratePdf();

        return (bytes, "application/pdf", $"experience-certificate-{s.StaffMember?.EmployeeCode ?? s.SettlementNumber}.pdf");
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
