using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

using Core.Application.Common;
namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Executes the business operations for processing the <see cref="GenerateComplianceReport"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class GenerateComplianceReportCommandHandler(
    IComplianceReportRepository reportRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    IIdEncryptionService enc
) : IRequestHandler<GenerateComplianceReportCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        GenerateComplianceReportCommand request, CancellationToken ct)
    {
        RegulationProfile? regulation = null;
        if (!string.IsNullOrWhiteSpace(request.RegulationCode))
        {
            regulation = await regulationRepo.GetByCodeAsync(
                request.RegulationCode.ToUpperInvariant(), ct);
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

        var report = new ComplianceReport
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            ReportType = request.ReportType,
            Title = reportTypeLabel,
            RegulationProfileId = regulation?.Id,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            IsReady = true,
            GeneratedAt = DateTime.UtcNow
        };

        await reportRepo.AddAsync(report, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success(enc.Encrypt(report.Id));
    }
}
