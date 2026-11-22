using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements IOverflowResourceDeactivator for the Identity module.
/// Used by Entitlements' OverflowPolicyExecutor to deactivate excess resources
/// when a tenant downgrades their edition.
///
/// All operations use LIFO order (most recently created first) and skip
/// protected/system resources.
/// </summary>
public sealed class OverflowResourceDeactivator : IOverflowResourceDeactivator
{
    private readonly IAdminRepository _adminRepo;
    private readonly IRoleRepository _roleRepo;
    private readonly IUserGroupRepository _userGroupRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<OverflowResourceDeactivator> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="OverflowResourceDeactivator"/>.
    /// </summary>
    public OverflowResourceDeactivator(
        IAdminRepository adminRepo,
        IRoleRepository roleRepo,
        IUserGroupRepository userGroupRepo,
        IIdentityUnitOfWork unitOfWork,
        ILogger<OverflowResourceDeactivator> logger
    )
    {
        _adminRepo = adminRepo;
        _roleRepo = roleRepo;
        _userGroupRepo = userGroupRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<int> DeactivateExcessAdminsAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    )
    {
        if (excessCount <= 0)
            return 0;

        // Get tenant admins ordered by most recently created (LIFO)
        var (admins, _) = await _adminRepo.GetPagedAsync(
            page: 1,
            pageSize: excessCount,
            isActive: true,
            accessibleTenantIds: [tenantId],
            ct: ct
        );

        // Filter out protected admins (super admins should not be deactivated)
        var toDeactivate = admins
            .Where(a => !a.IsSuperAdmin && !a.IsProtected)
            .Take(excessCount)
            .ToList();

        if (toDeactivate.Count == 0)
        {
            _logger.LogWarning(
                "No non-protected admins available to deactivate for tenant {TenantId}",
                tenantId
            );
            return 0;
        }

        var ids = toDeactivate.Select(a => a.Id);
        var affected = await _adminRepo.BulkUpdateStatusAsync(ids, isActive: false, ct: ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Deactivated {Count} excess admins for tenant {TenantId} (overflow policy)",
            affected,
            tenantId
        );

        return affected;
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteExcessRolesAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    )
    {
        if (excessCount <= 0)
            return 0;

        // Get tenant roles (non-system, non-deleted), ordered by most recent
        var roles = await _roleRepo.GetByTenantAsync(tenantId, ct);
        var toDelete = roles
            .Where(r => !r.IsSystem && !r.IsDeleted)
            .OrderByDescending(r => r.CreatedAt)
            .Take(excessCount)
            .ToList();

        if (toDelete.Count == 0)
        {
            _logger.LogWarning(
                "No non-system roles available to soft-delete for tenant {TenantId}",
                tenantId
            );
            return 0;
        }

        var affected = 0;
        foreach (var role in toDelete)
        {
            role.IsDeleted = true;
            role.DeletedAt = DateTime.UtcNow;
            affected++;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Soft-deleted {Count} excess roles for tenant {TenantId} (overflow policy)",
            affected,
            tenantId
        );

        return affected;
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteExcessUserGroupsAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    )
    {
        if (excessCount <= 0)
            return 0;

        var groups = await _userGroupRepo.GetByTenantIdAsync(tenantId, ct);
        var toDelete = groups
            .Where(g => !g.IsDeleted)
            .OrderByDescending(g => g.CreatedAt)
            .Take(excessCount)
            .ToList();

        if (toDelete.Count == 0)
        {
            _logger.LogWarning(
                "No user groups available to soft-delete for tenant {TenantId}",
                tenantId
            );
            return 0;
        }

        var affected = 0;
        foreach (var group in toDelete)
        {
            group.IsDeleted = true;
            group.DeletedAt = DateTime.UtcNow;
            affected++;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Soft-deleted {Count} excess user groups for tenant {TenantId} (overflow policy)",
            affected,
            tenantId
        );

        return affected;
    }
}
