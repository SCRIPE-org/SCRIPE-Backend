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

// ── Get Compliance Report By Id ────────────────────────────────────────────────

public record GetComplianceReportByIdQuery(Guid Id) : IQuery<ComplianceReportResponse>;

public class GetComplianceReportByIdQueryHandler(
    IComplianceReportRepository reportRepo
) : IQueryHandler<GetComplianceReportByIdQuery, ComplianceReportResponse>
{
    public async Task<Result<ComplianceReportResponse>> Handle(GetComplianceReportByIdQuery request, CancellationToken ct)
    {
        var report = await reportRepo.GetByIdAsync(request.Id);
        if (report is null)
            return Result.Failure<ComplianceReportResponse>(Error.NotFound("Report not found"));

        return Result.Success(new ComplianceReportResponse(
            report.Id.ToString(),
            report.ReportType,
            report.Title,
            report.RegulationProfile?.Code,
            report.PeriodStart,
            report.PeriodEnd,
            report.FileUrl,
            report.FileSizeBytes,
            report.IsReady,
            report.GeneratedAt
        ));
    }
}
