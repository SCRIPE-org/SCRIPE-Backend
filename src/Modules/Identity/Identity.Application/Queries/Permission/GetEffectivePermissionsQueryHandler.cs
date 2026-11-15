using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetEffectivePermissionsQuery - returns only permissions assigned to current user
/// </summary>
public sealed class GetEffectivePermissionsQueryHandler
    : IRequestHandler<GetEffectivePermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetEffectivePermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetEffectivePermissionsQueryHandler(
        IPermissionRepository permissionRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetEffectivePermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetEffectivePermissionsQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        // Filter to only permissions the user has
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );
        var permissions = allPermissions
            .Where(p => userPermissionCodes.Contains($"{p.Resource}.{p.Action}"))
            .ToList();

        // Filter by category if specified
        if (!string.IsNullOrEmpty(request.Category))
        {
            permissions = permissions
                .Where(p =>
                    p.Category?.Equals(request.Category, StringComparison.OrdinalIgnoreCase) == true
                )
                .ToList();
        }

        // Filter by search term
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLowerInvariant();
            permissions = permissions
                .Where(p =>
                    p.Resource.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || p.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (
                        p.DescriptionEn?.Contains(search, StringComparison.OrdinalIgnoreCase)
                        ?? false
                    )
                    || (
                        p.DescriptionAr?.Contains(search, StringComparison.OrdinalIgnoreCase)
                        ?? false
                    )
                )
                .ToList();
        }

        var orderedPermissions = permissions
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return _mapper.Map<List<PermissionResponse>>(orderedPermissions);
    }
}
