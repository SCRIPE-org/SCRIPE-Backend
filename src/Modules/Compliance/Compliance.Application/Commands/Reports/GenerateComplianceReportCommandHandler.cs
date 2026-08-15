using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Commands.Reports;

/// <summary>
/// Executes the business operations for processing the <see cref="GenerateComplianceReport"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class GenerateComplianceReportCommandHandler(
    IComplianceReportRepository reportRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    IIdEncryptionService enc,
    IFeatureChecker featureChecker
) : IRequestHandler<GenerateComplianceReportCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        GenerateComplianceReportCommand request,
        CancellationToken ct
    )
    {
        // Per-tenant quota only applies when there IS a tenant: a platform/system principal (no
        // TenantId -- only reachable here as a genuine platform-level caller, since the
        // feature-check pipeline behavior rejects any other no-tenant caller) is generating a
        // GLOBAL report, not consuming any one tenant's quota, so Compliance.Reports.MaxPerMonth
        // doesn't apply to it at all -- mirrors CreateRetentionPolicyCommandHandler. Previously
        // this checked the quota against request.TenantId directly (with no no-tenant guard at
        // all), and the controller coalesced a no-tenant caller to Guid.Empty before that -- so
        // with the default limit of 0, every global report generation was rejected outright.
        if (request.TenantId is { } tenantId)
        {
            var maxReports = await featureChecker.GetLimitAsync(
                tenantId,
                "Compliance.Reports.MaxPerMonth",
                ct
            );
            if (maxReports == 0)
            {
                return Result.Failure<string>(
                    Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        "Compliance reports are unavailable under your current edition."
                    )
                );
            }

            if (maxReports != -1)
            {
                var startOfMonth = new DateTime(
                    DateTime.UtcNow.Year,
                    DateTime.UtcNow.Month,
                    1,
                    0,
                    0,
                    0,
                    DateTimeKind.Utc
                );
                var currentCount = await reportRepo.CountAsync(
                    r =>
                        r.TenantId == tenantId && r.GeneratedAt >= startOfMonth && !r.IsDeleted,
                    ct
                );

                if (currentCount >= maxReports)
                {
                    return Result.Failure<string>(
                        Error.Validation(
                            ErrorCodes.QuotaExceeded,
                            $"Monthly compliance reports generation limit reached ({maxReports})."
                        )
                    );
                }
            }
        }
        RegulationProfile? regulation = null;
        if (!string.IsNullOrWhiteSpace(request.RegulationCode))
        {
            regulation = await regulationRepo.GetByCodeAsync(
                request.RegulationCode.ToUpperInvariant(),
                ct
            );
        }

        var reportTypeLabel = request.ReportType switch
        {
            "GDPR_Overview" => "GDPR Overview Report",
            "DSR_Summary" => "DSR Activity Summary",
            "Consent_Audit" => "Consent Audit Report",
            "Retention_Analysis" => "Retention Analysis Report",
            "Data_Inventory" => "Data Inventory Export",
            _ => request.ReportType.Replace("_", " "),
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
            GeneratedAt = DateTime.UtcNow,
        };

        await reportRepo.AddAsync(report, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success(enc.Encrypt(report.Id));
    }
}
