using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves scoped admin contact information for cross-module workflows.
/// </summary>
public sealed class AdminInfoResolver : IAdminInfoResolver
{
    private readonly IUserRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminInfoResolver"/>.
    /// </summary>
    public AdminInfoResolver(IUserRepository adminRepository, IDataScopeService dataScopeService)
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
    }

    /// <inheritdoc />
    public async Task<AdminBasicInfo?> GetAccessibleActiveAdminAsync(
        Guid adminId,
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
        if (admin is null || admin.IsDeleted || !admin.IsActive)
            return null;

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );

        if (!CanAccessAdmin(admin, accessibleTenantIds))
            return null;

        return new AdminBasicInfo(
            admin.Id,
            admin.Username,
            BuildDisplayName(admin),
            admin.Email,
            admin.TenantId,
            admin.Tenant?.Name,
            admin.TenantId is null && admin.IsSuperAdmin
        );
    }

    private static bool CanAccessAdmin(global::Identity.Domain.Entities.User admin, IReadOnlyList<Guid>? accessibleTenantIds)
    {
        // Null means true platform scope. Platform admins are visible only in this scope.
        if (accessibleTenantIds is null)
            return true;

        if (!admin.TenantId.HasValue)
            return false;

        return accessibleTenantIds.Contains(admin.TenantId.Value);
    }

    private static string BuildDisplayName(global::Identity.Domain.Entities.User admin)
    {
        var name = $"{admin.FirstName ?? string.Empty} {admin.LastName ?? string.Empty}".Trim();
        return string.IsNullOrWhiteSpace(name) ? admin.Username : name;
    }

    /// <inheritdoc />
    public async Task<Guid?> GetPlatformSuperAdminIdAsync(CancellationToken ct = default)
    {
        var admin = await _adminRepository.GetProtectedAdminAsync(null, ct);
        return admin is { IsSuperAdmin: true, IsDeleted: false } ? admin.Id : null;
    }

    /// <inheritdoc />
    public async Task<bool> IsActiveAdminAsync(Guid adminId, CancellationToken ct = default)
    {
        if (adminId == Guid.Empty)
            return false;

        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
        return admin is { IsDeleted: false, IsActive: true };
    }
}
