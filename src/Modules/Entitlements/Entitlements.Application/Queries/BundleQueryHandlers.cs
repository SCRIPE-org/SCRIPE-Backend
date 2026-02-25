using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>Handler for GetBundlesPagedQuery.</summary>
public sealed class GetBundlesPagedQueryHandler(
    IBundleRepository bundleRepo,
    IIdEncryptionService idEncryption
) : IQueryHandler<GetBundlesPagedQuery, PagedResult<BundleListResponse>>
{
    public async Task<Result<PagedResult<BundleListResponse>>> Handle(
        GetBundlesPagedQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await bundleRepo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = items
            .Select(b => new BundleListResponse(
                idEncryption.Encrypt(b.Id),
                b.Name,
                b.DisplayNameEn,
                b.DisplayNameAr,
                b.Description,
                b.Scope,
                b.IsSystem,
                b.IsRetired,
                b.PermissionRules?.Count(r => !r.IsDeleted) ?? 0,
                b.FeatureRules?.Count(r => !r.IsDeleted) ?? 0,
                b.CreatedAt
            ))
            .ToList();

        var pagedResult = new PagedResult<BundleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
        return pagedResult;
    }
}

/// <summary>Handler for GetBundleByIdQuery.</summary>
public sealed class GetBundleByIdQueryHandler(
    IBundleRepository bundleRepo,
    IIdEncryptionService idEncryption,
    ILocalizer l
) : IQueryHandler<GetBundleByIdQuery, BundleResponse>
{
    public async Task<Result<BundleResponse>> Handle(
        GetBundleByIdQuery request,
        CancellationToken ct
    )
    {
        var id = idEncryption.Decrypt(request.Id);
        var bundle = await bundleRepo.GetWithRulesAsync(id, ct);

        if (bundle is null)
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("bundle"));

        var response = new BundleResponse(
            idEncryption.Encrypt(bundle.Id),
            bundle.Name,
            bundle.DisplayNameEn,
            bundle.DisplayNameAr,
            bundle.Description,
            bundle.Scope,
            bundle.CreatedByTenantId?.ToString(),
            bundle.IsSystem,
            bundle.IsRetired,
            bundle
                .PermissionRules.Where(r => !r.IsDeleted)
                .Select(r => new BundlePermissionRuleDto(
                    idEncryption.Encrypt(r.Id),
                    r.PermissionCode,
                    r.Mode
                ))
                .ToList(),
            bundle
                .FeatureRules.Where(r => !r.IsDeleted)
                .Select(r => new BundleFeatureRuleDto(
                    idEncryption.Encrypt(r.Id),
                    r.FeatureName,
                    r.Value
                ))
                .ToList(),
            bundle.CreatedAt,
            bundle.ModifiedAt
        );

        return response;
    }
}
