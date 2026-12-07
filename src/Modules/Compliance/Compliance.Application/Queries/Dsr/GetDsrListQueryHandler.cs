using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Executes read operations to resolve the <see cref="GetDsrList"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetDsrListQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    IIdEncryptionService enc,
    ITenantInfoResolver tenantInfoResolver,
    ICurrentUser? currentUser = null,
    IRlsElevationScope? rlsElevation = null
) : IRequestHandler<GetDsrListQuery, Result<PagedResult<DsrListResponse>>>
{
    public async Task<Result<PagedResult<DsrListResponse>>> Handle(
        GetDsrListQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
        {
            return Result.Failure<PagedResult<DsrListResponse>>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (
            !currentUser.IsSystemProtectedAdmin && !currentUser.HasPermission("compliance_dsr.view")
        )
        {
            return Result.Failure<PagedResult<DsrListResponse>>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_dsr.view."
                )
            );
        }

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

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
            return Result.Failure<PagedResult<DsrListResponse>>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Cross-tenant DSR listing requires platform administrator access."
                )
            );
        }

        var scopedTenantId = isPlatformCaller ? request.TenantId : callerTenantId;

        using var rlsScope = isPlatformCaller
            ? rlsElevation?.Begin(RlsElevationReason.ComplianceDsr, "GetDsrList.PlatformCaller")
            : null;

        var allItems = await dsrRepo.FindAsync(
            dsr =>
                (!scopedTenantId.HasValue || dsr.TenantId == scopedTenantId)
                && (!request.Status.HasValue || dsr.Status == request.Status)
                && (!request.RequestType.HasValue || dsr.RequestType == request.RequestType)
                && (
                    string.IsNullOrEmpty(request.Search)
                    || dsr.SubjectEmail.Contains(request.Search)
                ),
            ct
        );

        var total = allItems.Count;
        var paged = allItems
            .OrderByDescending(d => d.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        // Batch-resolve tenant names to avoid N+1 -- same pattern as
        // Entitlements.GetInvoicesQueryHandler. Rows with a null TenantId (platform-level/global
        // DSRs) are skipped: they resolve to a null TenantName, not "Unknown".
        var tenantIds = paged
            .Where(d => d.TenantId.HasValue)
            .Select(d => d.TenantId!.Value)
            .Distinct()
            .ToList();
        var tenantInfoMap = await tenantInfoResolver.GetByIdsAsync(tenantIds, ct);

        var responses = paged
            .Select(dsr => new DsrListResponse(
                Id: enc.Encrypt(dsr.Id),
                SubjectEmail: dsr.SubjectEmail,
                SubjectType: dsr.SubjectType,
                RequestType: dsr.RequestType,
                Status: dsr.Status,
                RegulationCode: dsr.RegulationProfile?.Code ?? string.Empty,
                Deadline: dsr.Deadline,
                DaysRemaining: Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
                SlaPercent: CalculateSlaPercent(dsr.CreatedAt, dsr.Deadline),
                CreatedAt: dsr.CreatedAt,
                TenantName: dsr.TenantId.HasValue
                    ? tenantInfoMap.TryGetValue(dsr.TenantId.Value, out var info)
                        ? info.Name
                        : "Unknown"
                    : null
            ))
            .ToList();

        return Result.Success<PagedResult<DsrListResponse>>(
            new PagedResult<DsrListResponse>(responses, total, request.Page, request.PageSize)
        );
    }

    private static int CalculateSlaPercent(DateTime createdAt, DateTime deadline)
    {
        var total = (deadline - createdAt).TotalMinutes;
        var elapsed = (DateTime.UtcNow - createdAt).TotalMinutes;
        return total <= 0 ? 100 : (int)Math.Min(100, elapsed / total * 100);
    }
}
