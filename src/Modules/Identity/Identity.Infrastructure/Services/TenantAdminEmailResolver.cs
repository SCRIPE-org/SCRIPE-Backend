using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves tenant admin contact information for cross-module email notifications.
/// Bridges the gap between Entitlements (which needs to send emails) and Identity
/// (which owns admin/tenant data) via the Core.Application abstraction.
/// </summary>
public class TenantAdminEmailResolver : ITenantAdminEmailResolver
{
    private readonly IAdminRepository _adminRepo;
    private readonly ITenantRepository _tenantRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantAdminEmailResolver"/>.
    /// </summary>
    public TenantAdminEmailResolver(IAdminRepository adminRepo, ITenantRepository tenantRepo)
    {
        _adminRepo = adminRepo;
        _tenantRepo = tenantRepo;
    }

    /// <inheritdoc />
    public async Task<TenantAdminContact?> ResolveAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var admin = await _adminRepo.GetProtectedAdminAsync(tenantId, ct);
        if (admin == null || string.IsNullOrWhiteSpace(admin.Email))
            return null;

        var tenant = await _tenantRepo.GetByIdAsync(tenantId, ct);
        var tenantName = tenant?.Name ?? "Organization";

        var displayName = !string.IsNullOrWhiteSpace(admin.FirstName)
            ? $"{admin.FirstName} {admin.LastName}".Trim()
            : admin.Username ?? "Admin";

        return new TenantAdminContact(
            admin.Email,
            displayName,
            tenantName,
            tenant?.Code ?? "",
            admin.Id
        );
    }
}
