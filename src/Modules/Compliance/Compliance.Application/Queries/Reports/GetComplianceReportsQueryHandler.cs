using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

using Core.Application.Common;
namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceReports"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetComplianceReportsQueryHandler(
    IComplianceReportRepository reportRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetComplianceReportsQuery, Result<object>>
{
    public async Task<Result<object>> Handle(
        GetComplianceReportsQuery request, CancellationToken ct)
    {
        var all = await reportRepo.FindAsync(
            r => r.TenantId == request.TenantId, ct);

        var total = all.Count;
        var paged = all
            .OrderByDescending(r => r.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new ComplianceReportResponse(
                enc.Encrypt(r.Id),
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

        return Result.Success<object>(new
        {
            items = paged,
            totalCount = total,
            page = request.Page,
            pageSize = request.PageSize
        });
    }
}
