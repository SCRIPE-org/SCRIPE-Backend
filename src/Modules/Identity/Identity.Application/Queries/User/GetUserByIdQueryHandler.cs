using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for get user by ID query
/// </summary>
public sealed class GetUserByIdQueryHandler
    : IRequestHandler<GetUserByIdQuery, Result<UserResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUserByIdQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetUserByIdQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetUserByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<UserResponse>> Handle(GetUserByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.EncryptedId);
        if (!id.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var user = await _userRepository.GetWithRolesAsync(id.Value, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope
        // 1. Get accessible tenant IDs for the current user (using a relevant permission like "users.view")
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.view",
            ct
        );

        // 2. If restricted, check if the user belongs to an accessible tenant
        // If accessibleTenantIds is null, it means global access (Super User)
        if (accessibleTenantIds != null)
        {
            // If the target user has a tenant, it must be in the accessible list
            // If the target user is global (TenantId is null), typically only Super Users can see them.
            // However, logic can vary. Usually, if I am restricted to Tenant A, I shouldn't see Global Users unless I am one.
            // Safe default: proper strict check.

            // Case: Target User has a Tenant
            if (
                user.UserRoles.Any(ar =>
                    ar.TenantId.HasValue
                    && !accessibleTenantIds.Contains(ar.TenantId.GetValueOrDefault())
                )
            )
            {
                // If the user has ANY role in a tenant I don't have access to, hide it?
                // Or just check if they have ANY intersection?
                // Simpler: Check if the user is "in" a tenant I can access.
                // Operational users can hold roles in tenants.
                // Let's assume we check if we share ANY tenant access or if I can see them.

                // Better logic for Users:
                // A user might exist in multiple tenants.
                // If I have access to Tenant A, and this User has a role in Tenant A, I should see them.

                var userTenantIds = user
                    .UserRoles.Where(ar => ar.TenantId.HasValue)
                    .Select(ar => ar.TenantId.GetValueOrDefault())
                    .ToList();

                // If user has no tenant roles (Global only) AND I am restricted -> Hidden
                if (userTenantIds.Count == 0)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                }

                // If user has tenant roles, I must have access to at least one of them
                if (
                    userTenantIds.Count > 0
                    && !userTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
                )
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                }
            }
            else
            {
                // If user only has global roles (TenantId == null on UserRole), and accessibleTenantIds != null (I am not super user)
                // I probably shouldn't see global users.
                if (user.UserRoles.All(ar => !ar.TenantId.HasValue))
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                }
            }
        }

        var response = _mapper.Map<UserResponse>(user);

        // A tenant-restricted caller can be allowed to see this user (above) purely
        // because they share ONE tenant, but the user may hold roles in OTHER tenants
        // too. Re-derive Roles/Permissions from only the tenant(s) the caller can
        // actually access, so a multi-tenant user's other-tenant roles/permissions
        // never leak into a response a tenant-scoped caller can see.
        if (accessibleTenantIds != null)
        {
            var visibleRoles = user
                .UserRoles.Where(ar =>
                    !ar.IsDeleted
                    && ar.TenantId.HasValue
                    && accessibleTenantIds.Contains(ar.TenantId.Value)
                )
                .ToList();

            var visiblePermissions = visibleRoles
                .Where(ar => ar.IsActive)
                .SelectMany(ar => ar.Role?.RolePermissions ?? [])
                .Where(rp => rp.Permission != null)
                .Select(rp => rp.Permission.PermissionCode)
                .Distinct()
                .OrderBy(p => p)
                .ToList();

            response = response with
            {
                Roles = _mapper.Map<IReadOnlyList<UserRoleResponse>>(visibleRoles),
                Permissions = visiblePermissions,
            };
        }

        return response;
    }
}
