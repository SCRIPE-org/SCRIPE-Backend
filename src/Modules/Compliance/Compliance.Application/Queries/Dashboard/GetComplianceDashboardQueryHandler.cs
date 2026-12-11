using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceDashboard"/> query.
/// Uses server-side projected DSR aggregation so large export payloads are never materialized into RAM.
/// </summary>
public sealed class GetComplianceDashboardQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver,
    ICurrentUser? currentUser = null,
    IRlsElevationScope? rlsElevation = null
) : IRequestHandler<GetComplianceDashboardQuery, Result<ComplianceDashboardResponse>>
{
    public async Task<Result<ComplianceDashboardResponse>> Handle(
        GetComplianceDashboardQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
        {
            return Result.Failure<ComplianceDashboardResponse>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_dashboard.view")
        )
        {
            return Result.Failure<ComplianceDashboardResponse>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_dashboard.view."
                )
            );
        }

        var isPlatformCaller = ComplianceTenantScopeHelper.IsPlatformCaller(currentUser);

        var callerTenantId = currentUser.EffectiveTenantId
            ?? currentUser.ClaimTenantId
            ?? currentUser.TenantId
            ?? Guid.Empty;
        if (
            !isPlatformCaller
            && request.TenantId.HasValue
            && request.TenantId.Value != callerTenantId
        )
        {
            return Result.Failure<ComplianceDashboardResponse>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Cross-tenant compliance dashboard access requires platform administrator access."
                )
            );
        }

        var scopedTenantId = isPlatformCaller ? request.TenantId : callerTenantId;
        using var rlsScope = isPlatformCaller
            ? rlsElevation?.Begin(
                RlsElevationReason.ComplianceDsr,
                "GetComplianceDashboard.PlatformCaller"
            )
            : null;

        var now = DateTime.UtcNow;
        var summary = await dsrRepo.GetDashboardSummaryAsync(
            scopedTenantId,
            now,
            recentTake: 10,
            ct
        );

        var slaPercent =
            summary.TotalCompletedCount > 0
                ? Math.Round(
                    (double)summary.CompletedOnTimeCount / summary.TotalCompletedCount * 100,
                    1
                )
                : 100.0;

        // Consent analytics — compute opt-in rate and re-consent count
        var consentOptInRate = 0;
        var subjectsRequiringReConsent = 0;
        if (scopedTenantId.HasValue)
        {
            var optInCounts = await snapshotRepo.GetOptInRatesAsync(scopedTenantId.Value, ct);
            var totalOptIns = optInCounts.Values.DefaultIfEmpty(0).Sum();
            var purposeCount = optInCounts.Count;
            consentOptInRate =
                purposeCount > 0 ? (int)Math.Round((double)totalOptIns / purposeCount) : 0;

            var reConsentSubjects = await snapshotRepo.GetSubjectsRequiringReConsentAsync(
                scopedTenantId.Value,
                ct
            );
            subjectsRequiringReConsent = reConsentSubjects.Count;
        }

        var regulations = await regulationRepo.GetAllActiveAsync(ct);
        var regulationCoverage = regulations
            .Select(r => new RegulationCoverageResponse(r.Code, r.Name, r.IsActive, 0))
            .ToList();

        // Batch-resolve tenant names to avoid N+1 -- same pattern as GetDsrListQueryHandler.
        // Rows with a null TenantId (platform-level/global DSRs) resolve to a null TenantName.
        var recentTenantIds = summary
            .RecentDsrs.Where(d => d.TenantId.HasValue)
            .Select(d => d.TenantId!.Value)
            .Distinct()
            .ToList();
        var recentTenantInfoMap = await tenantInfoResolver.GetByIdsAsync(recentTenantIds, ct);

        var recentDsrs = summary
            .RecentDsrs.Select(dsr => new DsrListResponse(
                enc.Encrypt(dsr.Id),
                dsr.SubjectEmail,
                dsr.SubjectType,
                dsr.RequestType,
                dsr.Status,
                dsr.RegulationCode,
                dsr.Deadline,
                Math.Max(0, (int)(dsr.Deadline - now).TotalDays),
                (int)
                    Math.Min(
                        100,
                        (now - dsr.CreatedAt).TotalDays
                            / Math.Max(1, (dsr.Deadline - dsr.CreatedAt).TotalDays)
                            * 100
                    ),
                dsr.CreatedAt,
                dsr.TenantId.HasValue
                    ? recentTenantInfoMap.TryGetValue(dsr.TenantId.Value, out var info)
                        ? info.Name
                        : "Unknown"
                    : null
            ))
            .ToList();

        return Result.Success<ComplianceDashboardResponse>(
            new ComplianceDashboardResponse(
                OpenDsrCount: summary.OpenCount,
                PendingDsrCount: summary.PendingCount,
                OverdueDsrCount: summary.OverdueCount,
                SlaCompliancePercent: slaPercent,
                ConsentOptInRate: consentOptInRate,
                SubjectsRequiringReConsent: subjectsRequiringReConsent,
                RegulationCoverage: regulationCoverage,
                RecentDsrs: recentDsrs
            )
        );
    }
}
