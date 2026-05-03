using Compliance.Application.Abstractions;
using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Reports;

public record GenerateComplianceReportCommand(
    Guid TenantId,
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
) : ICommand<string>;

public class GenerateComplianceReportCommandHandler(
    IComplianceReportRepository reportRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<GenerateComplianceReportCommand, string>
{
    public async Task<Result<string>> Handle(
        GenerateComplianceReportCommand request, CancellationToken ct)
    {
        RegulationProfile? regulation = null;
        if (!string.IsNullOrWhiteSpace(request.RegulationCode))
        {
            regulation = await regulationRepo.GetByCodeAsync(
                request.RegulationCode.ToUpperInvariant(),
                ct);
        }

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

        return Result.Success(report.Id.ToString());
    }
}
