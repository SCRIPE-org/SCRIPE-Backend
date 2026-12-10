using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionsQuery.
/// Filters and projects the permission catalog at the database level with AstraFlow's registered projection,
/// then applies active-tenant live feature filtering and strips <c>PlatformOnly</c> permissions for tenant callers.
/// </summary>
public sealed class GetPermissionsQueryHandler
    : IRequestHandler<GetPermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly IPermissionListProjectionQuery _permissionQuery;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser? _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>Initializes a new instance of <see cref="GetPermissionsQueryHandler"/>.</summary>
    public GetPermissionsQueryHandler(
        IPermissionListProjectionQuery permissionQuery,
        IIdEncryptionService idEncryption,
        ICurrentUser? currentUser = null,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionQuery = permissionQuery;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>Handles the filtered permissions query and maps entities to response DTOs.</summary>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetPermissionsQuery request,
        CancellationToken ct
    )
    {
        var permissions = await _permissionQuery.ExecuteAsync(request.Category, request.Search, ct);
        var scoped = await PermissionCatalogTenantScopeHelper.FilterResponsesForCallerAsync(
            permissions,
            _currentUser,
            _featureChecker,
            _permissionCatalog,
            ct
        );

        return scoped
            .Select(permission =>
                permission with
                {
                    Id = _idEncryption.Encrypt(Guid.Parse(permission.Id)),
                    SupportedRecordScopes = _permissionCatalog
                        ?.GetByCode(permission.Code)
                        ?.SupportedRecordScopes,
                }
            )
            .ToList();
    }
}
