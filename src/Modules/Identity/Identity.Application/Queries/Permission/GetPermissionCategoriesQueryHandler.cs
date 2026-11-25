using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionCategoriesQuery
/// </summary>
public sealed class GetPermissionCategoriesQueryHandler
    : IRequestHandler<GetPermissionCategoriesQuery, Result<List<string>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetPermissionCategoriesQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    public GetPermissionCategoriesQueryHandler(
        IPermissionRepository permissionRepository,
        ICurrentUser? currentUser = null,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionRepository = permissionRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Handles <see cref="GetPermissionCategoriesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<string>>> Handle(
        GetPermissionCategoriesQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        var permissions = await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
            allPermissions,
            _currentUser,
            _featureChecker,
            _permissionCatalog,
            ct
        );

        var categories = permissions
            .Where(p => !string.IsNullOrEmpty(p.Category))
            .Select(p => p.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToList();

        return categories;
    }
}
