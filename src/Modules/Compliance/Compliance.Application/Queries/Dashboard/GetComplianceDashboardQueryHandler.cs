using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceDashboard"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetComplianceDashboardQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver,
    ICurrentUser? currentUser = null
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

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        var callerTenantId =
            currentUser.EffectiveTenantId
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

        // Fetch all active DSRs (not completed/cancelled/rejected)
        var allDsrs = await dsrRepo.FindAsync(
            d =>
                (!scopedTenantId.HasValue || d.TenantId == scopedTenantId)
                && d.Status != DsrStatus.Completed
                && d.Status != DsrStatus.Cancelled
                && d.Status != DsrStatus.Rejected,
            ct
        );

        var overdue = allDsrs.Where(d => d.Deadline < DateTime.UtcNow).ToList();
        var pending = allDsrs.Where(d => d.Status == DsrStatus.Pending).ToList();

        // SLA compliance: DSRs completed before deadline / total completed
        var completedDsrs = await dsrRepo.FindAsync(
            d =>
                d.Status == DsrStatus.Completed
                && (!scopedTenantId.HasValue || d.TenantId == scopedTenantId),
            ct
        );

        var totalCompleted = completedDsrs.Count;
        var completedOnTime = completedDsrs.Count(d => d.CompletedAt <= d.Deadline);
        var slaPercent =
            totalCompleted > 0
                ? Math.Round((double)completedOnTime / totalCompleted * 100, 1)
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

        var recentDsrsSource = allDsrs.OrderByDescending(d => d.CreatedAt).Take(10).ToList();

        // Batch-resolve tenant names to avoid N+1 -- same pattern as GetDsrListQueryHandler.
        // Rows with a null TenantId (platform-level/global DSRs) resolve to a null TenantName.
        var recentTenantIds = recentDsrsSource
            .Where(d => d.TenantId.HasValue)
            .Select(d => d.TenantId!.Value)
            .Distinct()
            .ToList();
        var recentTenantInfoMap = await tenantInfoResolver.GetByIdsAsync(recentTenantIds, ct);

        var recentDsrs = recentDsrsSource
            .Select(dsr => new DsrListResponse(
                enc.Encrypt(dsr.Id),
                dsr.SubjectEmail,
                dsr.SubjectType,
                dsr.RequestType,
                dsr.Status,
                dsr.RegulationProfile?.Code ?? string.Empty,
                dsr.Deadline,
                Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
                (int)
                    Math.Min(
                        100,
                        (DateTime.UtcNow - dsr.CreatedAt).TotalDays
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
                OpenDsrCount: allDsrs.Count,
                PendingDsrCount: pending.Count,
                OverdueDsrCount: overdue.Count,
                SlaCompliancePercent: slaPercent,
                ConsentOptInRate: consentOptInRate,
                SubjectsRequiringReConsent: subjectsRequiringReConsent,
                RegulationCoverage: regulationCoverage,
                RecentDsrs: recentDsrs
            )
        );
    }
}
