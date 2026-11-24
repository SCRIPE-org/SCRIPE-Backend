using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Executes read operations to resolve the <see cref="GetComplianceReports"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetComplianceReportsQueryHandler(
    IComplianceReportRepository reportRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver,
    ICurrentUser? currentUser = null
) : IRequestHandler<GetComplianceReportsQuery, Result<object>>
{
    public async Task<Result<object>> Handle(
        GetComplianceReportsQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
            return Result.Failure<object>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_reports.view")
        )
        {
            return Result.Failure<object>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_reports.view."
                )
            );
        }

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        IReadOnlyList<Compliance.Domain.Entities.ComplianceReport> all;
        if (isPlatformCaller)
        {
            all = await reportRepo.FindAsync(
                r => !request.TenantId.HasValue || r.TenantId == request.TenantId,
                ct
            );
        }
        else
        {
            var callerTenantId =
                currentUser.EffectiveTenantId
                ?? currentUser.ClaimTenantId
                ?? currentUser.TenantId
                ?? Guid.Empty;
            all =
                callerTenantId == Guid.Empty
                    ? []
                    : await reportRepo.FindAsync(
                        r => r.TenantId.HasValue && r.TenantId.Value == callerTenantId,
                        ct
                    );
        }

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
