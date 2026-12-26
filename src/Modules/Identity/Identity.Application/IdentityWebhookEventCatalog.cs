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
        // ─── User Lifecycle ────────────────────────────────────────
        registry.Register("user.created", "User", "New operational user account created");
        registry.Register("user.updated", "User", "Operational user profile or status changed");
        registry.Register("user.deleted", "User", "Operational user soft-deleted");
        registry.Register("user.blocked", "User", "Operational user account blocked");
        registry.Register("user.unblocked", "User", "Operational user account unblocked");
        registry.Register("user.invited", "User", "Operational user invited to platform");

        // ─── Role Lifecycle ────────────────────────────────────────
        registry.Register("role.created", "Role", "New role created");
        registry.Register("role.updated", "Role", "Role permissions or name changed");
        registry.Register("role.deleted", "Role", "Role soft-deleted");

        // ─── Tenant Lifecycle ──────────────────────────────────────
        registry.Register("tenant.created", "Tenant", "New tenant provisioned");
        registry.Register("tenant.updated", "Tenant", "Tenant settings changed");
        registry.Register("tenant.deleted", "Tenant", "Tenant soft-deleted");
        registry.Register("tenant.suspended", "Tenant", "Tenant suspended");
        registry.Register("tenant.reactivated", "Tenant", "Tenant account reactivated");
        registry.Register(
            "tenant.permissions_updated",
            "Tenant",
            "Tenant available permissions changed"
        );

        // ─── Customer Account Lifecycle ────────────────────────────────────────
        registry.Register(
            "customer_account.created",
            "Customer Account",
            "New customer account registered"
        );
        registry.Register(
            "customer_account.updated",
            "Customer Account",
            "Customer account profile changed"
        );
        registry.Register(
            "customer_account.deleted",
            "Customer Account",
            "Customer account soft-deleted"
        );
        registry.Register(
            "customer_account.blocked",
            "Customer Account",
            "Customer account blocked"
        );
        registry.Register(
            "customer_account.unblocked",
            "Customer Account",
            "Customer account unblocked"
        );
        registry.Register(
            "customer_account.invited",
            "Customer Account",
            "Customer invited to the platform"
        );

        // ─── Security Events ───────────────────────────────────────
        registry.Register("security.login_failed", "Security", "Failed login attempt");
        registry.Register(
            "security.account_locked",
            "Security",
            "Account locked after max attempts"
        );
        registry.Register("security.2fa_enabled", "Security", "Two-factor authentication enabled");
        registry.Register("security.password_changed", "Security", "User changed their password");
        registry.Register(
            "security.password_reset_requested",
            "Security",
            "Password reset initiated"
        );

        // ─── OAuth Application Lifecycle ───────────────────────────
        registry.Register("oauth_app.created", "OAuth", "OAuth application created");
        registry.Register("oauth_app.updated", "OAuth", "OAuth application updated");
        registry.Register("oauth_app.deleted", "OAuth", "OAuth application deleted");
        registry.Register(
            "oauth_app.secret_regenerated",
            "OAuth",
            "OAuth application secret regenerated"
        );

        // ─── User Group Lifecycle ──────────────────────────────────
        registry.Register("user_group.created", "User Group", "User group created");
        registry.Register("user_group.updated", "User Group", "User group updated");
        registry.Register("user_group.deleted", "User Group", "User group deleted");

        // ─── Tenant Domain Lifecycle ───────────────────────────────
        registry.Register("tenant_domain.added", "Tenant Domain", "Custom domain added to tenant");
        registry.Register(
            "tenant_domain.removed",
            "Tenant Domain",
            "Custom domain removed from tenant"
        );
        registry.Register("tenant_domain.verified", "Tenant Domain", "Custom domain DNS verified");

        // ─── Identity Provider Lifecycle ───────────────────────────
        registry.Register(
            "identity_provider.created",
            "Identity Provider",
            "SSO/SAML identity provider created"
        );
        registry.Register(
            "identity_provider.updated",
            "Identity Provider",
            "Identity provider configuration updated"
        );
        registry.Register(
            "identity_provider.deleted",
            "Identity Provider",
            "Identity provider deleted"
        );
    }
}
