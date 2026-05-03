using Compliance.Application.Abstractions;
using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Reports;

// ── Generate Compliance Report Command ────────────────────────────────────────

public record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>;  // returns the new report ID

public class GenerateComplianceReportCommandHandler(
    IComplianceReportRepository reportRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    IReportJobDispatcher reportJobDispatcher
) : ICommandHandler<GenerateComplianceReportCommand, string>
{
    public async Task<Result<string>> Handle(
        GenerateComplianceReportCommand request, CancellationToken ct)
    {
        // Resolve regulation if code provided
        RegulationProfile? regulation = null;
        if (!string.IsNullOrWhiteSpace(request.RegulationCode))
        {
            regulation = await regulationRepo.GetByCodeAsync(
                request.RegulationCode.ToUpperInvariant(), ct);
        }

        // Build a human-readable title
        var reportTypeLabel = request.ReportType switch
        {
            "GDPR_Overview" => "GDPR Overview Report",
            "DSR_Summary" => "DSR Activity Summary",
            "Consent_Audit" => "Consent Audit Report",
            "Retention_Analysis" => "Retention Analysis Report",
            "Data_Inventory" => "Data Inventory Export",
            _ => request.ReportType.Replace("_", " ")
        };

        var report = new Domain.Entities.ComplianceReport
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            ReportType = request.ReportType,
            Title = reportTypeLabel,
            RegulationProfileId = regulation?.Id,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            IsReady = false,
        };

        await reportRepo.AddAsync(report, ct);
        await uow.SaveChangesAsync(ct);

        // ── CRITICAL FIX: Dispatch background job to mark report as Ready ──────
        // Previously missing — reports stayed Pending indefinitely without this.
        reportJobDispatcher.EnqueueReportGeneration(report.Id);

        return Result.Success(report.Id.ToString());
    }
}
