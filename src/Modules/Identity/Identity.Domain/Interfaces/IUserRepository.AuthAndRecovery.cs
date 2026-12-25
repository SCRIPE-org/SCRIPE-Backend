using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Partial contract for <see cref="IUserRepository"/> covering authentication and account recovery queries.
/// </summary>
public partial interface IUserRepository
{
    /// <summary>Looks up an admin by username or email for login within the requested tenant context.</summary>
    Task<global::Identity.Domain.Entities.User?> GetByIdentifierForLoginAsync(
        string identifier,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an admin by ID for account setup operations, bypassing global tenant query filters
    /// and eagerly loading Tenant information.
    /// Tracked by change tracker so setup token updates can be saved.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetByIdForAccountSetupAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get an admin by their account setup token hash.
    /// Used for the token-based account activation flow.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetBySetupTokenHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Find all admin records with the given email across ALL tenants (including platform).
    /// Used by the credentials-first workspace discovery flow.
    /// Returns active, non-deleted admins ordered: platform admin first, then tenant admins.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find all admin records matching an email across all tenants and validate their password.
    /// Used for the multi-workspace login flow: validate creds → return workspace list.
    /// Returns all admins whose password hash matches (not locked out, active, activated).
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByEmailForLoginDiscoveryAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an admin by their passwordless magic-link login token hash.
    /// Includes Tenant navigation for suspension checks.
    /// Returns null if not found, expired, or already consumed.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetByMagicLinkTokenHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Get ALL admins that share the same magic-link token hash.
    /// Used for multi-workspace magic-link: one token is stored on every admin record
    /// for the email. Returns all non-expired records so the verify handler can decide
    /// whether to issue JWT directly (single) or show workspace picker (multiple).
    /// Includes Tenant and Settings navigation properties.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find all admin records matching an identifier (email, username, or phone)
    /// across ALL tenants. Used by phone OTP and other passwordless flows to discover
    /// workspaces when no tenantId is specified in the request.
    /// Returns active, non-deleted admins ordered: platform admin first, then tenant admins.
    /// Includes Tenant and Tenant.Settings navigation for workspace picker display.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> FindByIdentifierAcrossTenantsAsync(
        string identifier,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single admin by email, bypassing the global tenant query filter.
    /// Used for anonymous flows (password reset, account recovery) where CurrentTenantId is null
    /// and the normal tenant filter would hide tenant admins.
    /// When tenantId is provided: returns the admin for that specific tenant.
    /// When tenantId is null: returns platform admin first, then any match.
    /// Returns a tracked entity so modifications can be saved via UnitOfWork.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get ALL admins matching an email across ALL tenants, bypassing the global tenant query filter.
    /// Returns tracked entities (no AsNoTracking) so they can be modified and saved.
    /// Used for multi-workspace password reset where multiple admin records must be updated.
    /// Includes Tenant navigation for display and scope validation.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetAllByEmailForPasswordResetAsync(
        string email,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads untracked, non-deleted admins by id (ambient tenant filters bypassed) with tenant and tenant settings.
    /// Platform admin first, then ordered by tenant name. Used by the SSO workspace picker.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetByIdsWithTenantAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads a tracked, non-deleted admin with its tenant by ID, bypassing ambient tenant query filters.
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> GetByIdTrackedWithTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Atomically redeems a magic-link token with one set-based UPDATE (clears hash and expiry on every row that
    /// still holds an unexpired copy). Returns the affected-row count; 0 means replay, a lost race, or expiry.
    /// </summary>
    Task<int> TryConsumeMagicLinkTokenAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Directly updates MagicLinkTokenHash and MagicLinkTokenExpiry for a set of admin IDs
    /// via a single SQL UPDATE, bypassing EF change tracking.
    /// Required because FindByEmailAcrossTenantsAsync returns AsNoTracking entities;
    /// modifying them and calling SaveChanges silently writes nothing.
    /// </summary>
    Task UpdateMagicLinkTokenAsync(
        IReadOnlyList<Guid> adminIds,
        string tokenHash,
        DateTime expiry,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically increments <see cref="Admin.AccountSetupTokenFailedAttempts"/> while below
    /// <paramref name="maxAttempts"/> and returns true when incremented.
    /// </summary>
    Task<bool> TryIncrementSetupTokenFailedAttemptsAsync(
        Guid adminId,
        int maxAttempts = 5,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically consumes a valid unactivated <see cref="Admin.AccountSetupTokenHash"/> in SQL,
    /// clearing the hash, expiry, and attempt counter. Returns false if already consumed, expired, or locked.
    /// </summary>
    Task<bool> TryConsumeSetupTokenAsync(
        Guid adminId,
        string expectedTokenHash,
        DateTime utcNow,
        CancellationToken ct = default
    );

    /// <summary>
    /// Safely attaches a detached <see cref="Admin"/> without clearing tracked navigations or colliding with tracked
    /// related entities, marking only mutated password/lockout scalar fields as modified.
    /// </summary>
    void MarkPasswordCredentialsUpdated(global::Identity.Domain.Entities.User admin);
}
