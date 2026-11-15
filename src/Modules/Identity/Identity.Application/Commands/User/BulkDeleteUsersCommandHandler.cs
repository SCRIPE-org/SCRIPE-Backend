using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteUsersCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkDeleteUsersCommandHandler
    : IRequestHandler<BulkDeleteUsersCommand, Result<int>>
{
    private readonly IUserRepository _userRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteUsersCommandHandler"/> class.
    /// </summary>
    public BulkDeleteUsersCommandHandler(
        IUserRepository userRepository,
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles the bulk delete users operation.
    /// </summary>
    public async Task<Result<int>> Handle(BulkDeleteUsersCommand request, CancellationToken ct)
    {
        // 1. Get Current Admin ID
        if (_currentUser.Id == null)
            return Result.Failure<int>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"])
            );

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);

        if (admin == null)
            return Result.Failure<int>(
                Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"))
            );

        // 2. Check Permissions / Scoping
        IEnumerable<Guid>? allowedTenantIds = null;

        // If Super Admin (has global role/permission), allow all (retain null allowedTenantIds)
        // Simplification: Check if any role is 'SUPER_ADMIN' or has global 'users.delete' permission.
        // For this refactor, let's assume if they have a Role on a Tenant, they are limited.
        // If they have a Role with NO TenantId (System Role), they are Global.

        var isGlobal = admin.AdminRoles.Any(ar => ar.TenantId == null);

        if (!isGlobal)
        {
            var explicitlyAssignedTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .Distinct()
                .ToList();

            var allAllowedTenants = new HashSet<Guid>();

            foreach (var tenantId in explicitlyAssignedTenantIds)
            {
                allAllowedTenants.Add(tenantId);
                var subtree = await _tenantRepository.GetSubtreeAsync(tenantId, ct);
                foreach (var t in subtree)
                {
                    allAllowedTenants.Add(t.Id);
                }
            }

            allowedTenantIds = allAllowedTenants;
        }

        // 3. Execute
        var count = await _userRepository.BulkDeleteAsync(
            request.Ids,
            allowedTenantIds,
            request.Search,
            request.IsActive,
            ct
        );

        return count;
    }
}
