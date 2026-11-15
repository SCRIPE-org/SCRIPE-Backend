using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for get admin by ID query
/// </summary>
public sealed class GetAdminByIdQueryHandler
    : IRequestHandler<GetAdminByIdQuery, Result<AdminResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAdminByIdQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetAdminByIdQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetAdminByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<AdminResponse>> Handle(GetAdminByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.EncryptedId);
        if (!id.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var admin = await _adminRepository.GetWithRolesAsync(id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope
        // 1. Get accessible tenant IDs for the current user (using a relevant permission like "admins.view")
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );

        // 2. If restricted, check if the admin belongs to an accessible tenant
        // If accessibleTenantIds is null, it means global access (Super Admin)
        if (accessibleTenantIds != null)
        {
            // If the target admin has a tenant, it must be in the accessible list
            // If the target admin is global (TenantId is null), typically only Super Admins can see them.
            // However, logic can vary. Usually, if I am restricted to Tenant A, I shouldn't see Global Admins unless I am one.
            // Safe default: proper strict check.

            // Case: Target Admin has a Tenant
            if (
                admin.AdminRoles.Any(ar =>
                    ar.TenantId.HasValue
                    && !accessibleTenantIds.Contains(ar.TenantId.GetValueOrDefault())
                )
            )
            {
                // If the admin has ANY role in a tenant I don't have access to, hide it?
                // Or just check if they have ANY intersection?
                // Simpler: Check if the admin is "in" a tenant I can access.
                // Unlike users, Admins have roles in tenants.
                // Let's assume we check if we share ANY tenant access or if I can see them.

                // Better logic for Admins:
                // An admin might exist in multiple tenants.
                // If I have access to Tenant A, and this Admin has a role in Tenant A, I should see them.

                var adminTenantIds = admin
                    .AdminRoles.Where(ar => ar.TenantId.HasValue)
                    .Select(ar => ar.TenantId.GetValueOrDefault())
                    .ToList();

                // If admin has no tenant roles (Global only) AND I am restricted -> Hidden
                if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
                }

                // If admin has tenant roles, I must have access to at least one of them
                if (
                    adminTenantIds.Count > 0
                    && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
                )
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
                }
            }
            else
            {
                // If admin only has global roles (TenantId == null on AdminRole), and accessibleTenantIds != null (I am not super admin)
                // I probably shouldn't see global admins.
                if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue))
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
                }
            }
        }

        var response = _mapper.Map<AdminResponse>(admin);

        // A tenant-restricted caller can be allowed to see this admin (above) purely
        // because they share ONE tenant, but the admin may hold roles in OTHER tenants
        // too. Re-derive Roles/Permissions from only the tenant(s) the caller can
        // actually access, so a multi-tenant admin's other-tenant roles/permissions
        // never leak into a response a tenant-scoped caller can see.
        if (accessibleTenantIds != null)
        {
            var visibleRoles = admin
                .AdminRoles.Where(ar =>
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
                Roles = _mapper.Map<IReadOnlyList<AdminRoleResponse>>(visibleRoles),
                Permissions = visiblePermissions,
            };
        }

        return response;
    }
}
