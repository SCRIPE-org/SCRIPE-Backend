using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRolesQuery - with tenant access filtering
/// </summary>
public sealed class GetRolesQueryHandler
    : IRequestHandler<GetRolesQuery, Result<PagedResult<RoleListItemResponse>>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetRolesQueryHandler"/>.
    /// </summary>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetRolesQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetRolesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<RoleListItemResponse>>> Handle(
        GetRolesQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID");
        }

        if (!_currentUser.HasPermission("roles.view"))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have permission to view roles."
            );

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.view",
            ct
        );

        if (tenantId.HasValue)
        {
            if (
                !_currentUser.CanAccessTenant(tenantId.Value)
                || (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId.Value))
            )
                return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");
        }
        else if (
            (request.Strict || accessibleTenantIds is null || !_currentUser.TenantId.HasValue)
            && !_currentUser.CanAccessTenant(null)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "Roles not found");
        }

        // For roles: include global roles (TenantId = null) + roles in accessible tenants
        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _roleRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    tenantId,
                    request.Search,
                    accessibleTenantIds,
                    request.Strict,
                    ct
                )
                : await _roleRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    tenantId,
                    request.Search,
                    accessibleTenantIds,
                    request.Strict,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = _mapper.Map<List<RoleListItemResponse>>(items);
        return new PagedResult<RoleListItemResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
