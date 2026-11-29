using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Provides tenant resource counts for cross-module consumption.
/// Used by the Entitlements module for trial snapshot capture.
/// </summary>
public sealed class TenantResourceCountProvider : ITenantResourceCountProvider
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IUserGroupRepository _userGroupRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantResourceCountProvider"/>.
    /// </summary>
    public TenantResourceCountProvider(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IUserGroupRepository userGroupRepository
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _tenantRepository = tenantRepository;
        _userGroupRepository = userGroupRepository;
    }

    /// <inheritdoc />
    public async Task<int> GetAdminCountAsync(Guid tenantId, CancellationToken ct = default) =>
        await _adminRepository.CountByTenantIdAsync(tenantId, ct);

    /// <inheritdoc />
    public async Task<int> GetRoleCountAsync(Guid tenantId, CancellationToken ct = default) =>
        await _roleRepository.CountByTenantIdAsync(tenantId, ct);

    /// <inheritdoc />
    public async Task<int> GetSubTenantCountAsync(Guid tenantId, CancellationToken ct = default) =>
        await _tenantRepository.CountChildrenAsync(tenantId, ct);

    /// <inheritdoc />
    public async Task<int> GetUserGroupCountAsync(Guid tenantId, CancellationToken ct = default) =>
        await _userGroupRepository.CountByTenantIdAsync(tenantId, ct);
}
