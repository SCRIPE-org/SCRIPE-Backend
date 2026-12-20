using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Permission;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handles <see cref="GetRoleTemplatesQuery"/> by filtering curated role templates against
/// the caller's active tenant Edition features and computing live matched permission counts.
/// </summary>
public sealed class GetRoleTemplatesQueryHandler
    : IRequestHandler<GetRoleTemplatesQuery, Result<List<RoleTemplateResponse>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    public GetRoleTemplatesQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    public async Task<Result<List<RoleTemplateResponse>>> Handle(
        GetRoleTemplatesQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        var isTenantScoped = PermissionCatalogTenantScopeHelper.TryResolveTenantFilterContext(
            _currentUser,
            out var activeTenantId
        );

        IEnumerable<Identity.Domain.Entities.Permission> scopedPool;
        if (!isTenantScoped)
        {
            scopedPool = allPermissions;
        }
        else if (activeTenantId is null)
        {
            scopedPool = [];
        }
        else
        {
            var tenantPermIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                activeTenantId.Value,
                ct
            );
            var permIdSet = tenantPermIds.ToHashSet();
            scopedPool = allPermissions.Where(p => !p.PlatformOnly && permIdSet.Contains(p.Id));
        }

        var availablePermissions =
            _featureChecker is not null && _permissionCatalog is not null
                ? (
                    await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
                        scopedPool,
                        _currentUser,
                        _featureChecker,
                        _permissionCatalog,
                        ct
                    )
                ).ToList()
                : scopedPool.ToList();

        var responses = new List<RoleTemplateResponse>();
        foreach (var template in RoleTemplateCatalog.All)
        {
            if (
                !string.IsNullOrWhiteSpace(request.Category)
                && !template.Category.Equals(
                    request.Category.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                continue;
            }

            if (isTenantScoped)
            {
                if (activeTenantId is null)
                    continue;

                if (
                    _featureChecker is not null
                    && !string.IsNullOrWhiteSpace(template.RequiredFeatureName)
                    && !await _featureChecker.IsEnabledAsync(
                        activeTenantId.Value,
                        template.RequiredFeatureName,
                        ct
                    )
                )
                {
                    continue;
                }
            }

            var matchedCount = availablePermissions.Count(p =>
                template.ResolvePermission(p).Included
            );
            if (isTenantScoped && matchedCount == 0)
                continue;

            responses.Add(
                new RoleTemplateResponse(
                    Key: template.Key,
                    DefaultCode: template.DefaultCode,
                    Category: template.Category,
                    RequiredFeatureName: template.RequiredFeatureName,
                    NameEn: template.NameEn,
                    NameAr: template.NameAr,
                    DescriptionEn: template.DescriptionEn,
                    DescriptionAr: template.DescriptionAr,
                    ReadScopeSummary: template.ReadScopeSummary,
                    WriteScopeSummary: template.WriteScopeSummary,
                    RecommendedForEn: template.RecommendedForEn,
                    RecommendedForAr: template.RecommendedForAr,
                    MatchedPermissionCount: matchedCount
                )
            );
        }

        return responses;
    }
}
