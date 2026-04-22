using Core.Application.Abstractions;

namespace Identity.Application;

/// <summary>
/// Declares all webhook event types owned by the Identity module.
/// Implements <see cref="IWebhookEventCatalog"/> for auto-discovery at startup.
///
/// Each event key follows the pattern: "{entity}.{action}"
/// Categories group events in the webhook subscription UI.
/// </summary>
internal sealed class IdentityWebhookEventCatalog : IWebhookEventCatalog
{
    public void Register(IWebhookEventRegistry registry)
    {
        // ─── Admin Lifecycle ───────────────────────────────────────
        registry.Register("admin.created", "Admin", "New admin account created");
        registry.Register("admin.updated", "Admin", "Admin profile or status changed");
        registry.Register("admin.deleted", "Admin", "Admin soft-deleted");
        registry.Register("admin.blocked", "Admin", "Admin account blocked");
        registry.Register("admin.unblocked", "Admin", "Admin account unblocked");

        // ─── Role Lifecycle ────────────────────────────────────────
        registry.Register("role.created", "Role", "New role created");
        registry.Register("role.updated", "Role", "Role permissions or name changed");
        registry.Register("role.deleted", "Role", "Role soft-deleted");

        // ─── Tenant Lifecycle ──────────────────────────────────────
        registry.Register("tenant.created", "Tenant", "New tenant provisioned");
        registry.Register("tenant.updated", "Tenant", "Tenant settings changed");
        registry.Register("tenant.suspended", "Tenant", "Tenant suspended");

        // ─── User Lifecycle ────────────────────────────────────────
        registry.Register("user.created", "User", "New user registered");
        registry.Register("user.updated", "User", "User profile changed");
        registry.Register("user.deleted", "User", "User soft-deleted");

        // ─── Security Events ───────────────────────────────────────
        registry.Register("security.login_failed", "Security", "Failed login attempt");
        registry.Register("security.account_locked", "Security", "Account locked after max attempts");
        registry.Register("security.2fa_enabled", "Security", "Two-factor authentication enabled");
    }
}
