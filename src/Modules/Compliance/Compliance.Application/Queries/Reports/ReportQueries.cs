using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Reports;

// ── Get Compliance Reports ─────────────────────────────────────────────────────

public record GetComplianceReportsQuery(
    Guid TenantId,
    int Page = 1,
    int PageSize = 20
) : IQuery<object>;

public class GetComplianceReportsQueryHandler(
    IComplianceReportRepository reportRepo
) : IQueryHandler<GetComplianceReportsQuery, object>
{
    public async Task<Result<object>> Handle(GetComplianceReportsQuery request, CancellationToken ct)
    {
        var all = await reportRepo.FindAsync(
            r => r.TenantId == request.TenantId, ct);

        var total = all.Count;
        var paged = all
            .OrderByDescending(r => r.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new ComplianceReportResponse(
                r.Id.ToString(),
                r.ReportType,
                r.Title,
                r.RegulationProfile?.Code,
                r.PeriodStart,
                r.PeriodEnd,
                r.FileUrl,
                r.FileSizeBytes,
                r.IsReady,
                r.GeneratedAt
            )).ToList();

        return Result.Success<object>(new { items = paged, totalCount = total, page = request.Page, pageSize = request.PageSize });
    }
}
