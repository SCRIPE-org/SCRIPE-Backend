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
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver
) : IRequestHandler<GetComplianceReportsQuery, Result<object>>
{
    public async Task<Result<object>> Handle(
        GetComplianceReportsQuery request,
        CancellationToken ct
    )
    {
        // No tenant filter (null) shows every tenant's reports -- same "cross-tenant by design"
        // shape as GetDsrListQueryHandler. Previously this compared against a non-nullable
        // TenantId, so a Super Admin's Guid.Empty-coalesced call (see the controller) matched
        // nothing.
        var all = await reportRepo.FindAsync(
            r => !request.TenantId.HasValue || r.TenantId == request.TenantId,
            ct
        );

        var total = all.Count;
        var pagedReports = all.OrderByDescending(r => r.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        // Batch-resolve tenant names to avoid N+1 -- same pattern as GetDsrListQueryHandler.
        // Rows with a null TenantId (platform-level/global reports) resolve to a null TenantName.
        var tenantIds = pagedReports
            .Where(r => r.TenantId.HasValue)
            .Select(r => r.TenantId!.Value)
            .Distinct()
            .ToList();
        var tenantInfoMap = await tenantInfoResolver.GetByIdsAsync(tenantIds, ct);

        var paged = pagedReports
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
                r.GeneratedAt,
                r.TenantId.HasValue
                    ? tenantInfoMap.TryGetValue(r.TenantId.Value, out var info)
                        ? info.Name
                        : "Unknown"
                    : null
            ))
            .ToList();

        return Result.Success<object>(
            new
            {
                items = paged,
                totalCount = total,
                page = request.Page,
                pageSize = request.PageSize,
            }
        );
    }
}
