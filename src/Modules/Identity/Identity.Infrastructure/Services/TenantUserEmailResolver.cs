using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves tenant user contact information for cross-module email notifications.
/// Bridges the gap between Entitlements (which needs to send emails) and Identity
/// (which owns user/tenant data) via the Core.Application abstraction.
/// </summary>
public class TenantUserEmailResolver : ITenantUserEmailResolver
{
    private readonly IUserRepository _userRepo;
    private readonly ITenantRepository _tenantRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantUserEmailResolver"/>.
    /// </summary>
    public TenantUserEmailResolver(IUserRepository userRepo, ITenantRepository tenantRepo)
    {
        _userRepo = userRepo;
        _tenantRepo = tenantRepo;
    }

    /// <inheritdoc />
    public async Task<TenantUserContact?> ResolveAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var user = await _userRepo.GetProtectedUserAsync(tenantId, ct);
        if (user == null || string.IsNullOrWhiteSpace(user.Email))
            return null;

        var tenant = await _tenantRepo.GetByIdAsync(tenantId, ct);
        var tenantName = tenant?.Name ?? "Organization";

        var displayName = !string.IsNullOrWhiteSpace(user.FirstName)
            ? $"{user.FirstName} {user.LastName}".Trim()
            : user.Username ?? "User";

        return new TenantUserContact(
            user.Email,
            displayName,
            tenantName,
            tenant?.Code ?? "",
            user.Id
        );
    }
}
