using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Dashboard;

public record GetComplianceDashboardQuery(Guid? TenantId) : IQuery<ComplianceDashboardResponse>;

public class GetComplianceDashboardQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo
) : IQueryHandler<GetComplianceDashboardQuery, ComplianceDashboardResponse>
{
    public async Task<Result<ComplianceDashboardResponse>> Handle(
        GetComplianceDashboardQuery request, CancellationToken ct)
    {
        // Fetch all active DSRs (not completed/cancelled/rejected)
        var allDsrs = await dsrRepo.FindAsync(d =>
            (!request.TenantId.HasValue || d.TenantId == request.TenantId) &&
            d.Status != DsrStatus.Completed &&
            d.Status != DsrStatus.Cancelled &&
            d.Status != DsrStatus.Rejected, ct);

        var overdue = allDsrs.Where(d => d.Deadline < DateTime.UtcNow).ToList();
        var pending = allDsrs.Where(d => d.Status == DsrStatus.Pending).ToList();

        // SLA compliance: DSRs completed before deadline / total completed
        var completedDsrs = await dsrRepo.FindAsync(d =>
            d.Status == DsrStatus.Completed &&
            (!request.TenantId.HasValue || d.TenantId == request.TenantId), ct);

        var totalCompleted = completedDsrs.Count;
        var completedOnTime = completedDsrs.Count(d => d.CompletedAt <= d.Deadline);
        var slaPercent = totalCompleted > 0
            ? Math.Round((double)completedOnTime / totalCompleted * 100, 1)
            : 100.0;

        var regulations = await regulationRepo.GetAllActiveAsync(ct);
        var regulationCoverage = regulations.Select(r => new RegulationCoverageResponse(
            r.Code, r.Name, r.IsActive, 0)).ToList();

        var recentDsrs = allDsrs
            .OrderByDescending(d => d.CreatedAt)
            .Take(10)
            .Select(dsr => new DsrListResponse(
                dsr.Id.ToString(), dsr.SubjectEmail, dsr.SubjectType, dsr.RequestType, dsr.Status,
                dsr.RegulationProfile?.Code ?? string.Empty, dsr.Deadline,
                Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
                (int)Math.Min(100, (DateTime.UtcNow - dsr.CreatedAt).TotalDays /
                    Math.Max(1, (dsr.Deadline - dsr.CreatedAt).TotalDays) * 100),
                dsr.CreatedAt))
            .ToList();

        return Result.Success<ComplianceDashboardResponse>(new ComplianceDashboardResponse(
            OpenDsrCount: allDsrs.Count,
            PendingDsrCount: pending.Count,
            OverdueDsrCount: overdue.Count,
            SlaCompliancePercent: slaPercent,
            ConsentOptInRate: 0,
            SubjectsRequiringReConsent: 0,
            RegulationCoverage: regulationCoverage,
            RecentDsrs: recentDsrs
        ));
    }
}
