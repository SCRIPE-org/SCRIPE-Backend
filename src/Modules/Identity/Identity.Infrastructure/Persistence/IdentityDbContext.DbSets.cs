using Core.Domain.Entities;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core DbSet property declarations for <see cref="IdentityDbContext"/>.
/// </summary>
public abstract partial class IdentityDbContext
{
    // Identity Entities

    /// <summary>Gets the administrators set.</summary>
    public DbSet<Admin> Admins => Set<Admin>();

    /// <summary>Gets the end-users set.</summary>
    public DbSet<CustomerAccount> CustomerAccounts => Set<CustomerAccount>();

    /// <summary>Gets the roles set.</summary>
    public DbSet<Role> Roles => Set<Role>();

    /// <summary>Gets the permissions catalog set.</summary>
    public DbSet<Permission> Permissions => Set<Permission>();

    /// <summary>Gets the tenants set.</summary>
    public DbSet<Tenant> Tenants => Set<Tenant>();

    /// <summary>Gets the administrator role assignments set.</summary>
    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();

    /// <summary>Gets the role permission assignments set.</summary>
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    /// <summary>Gets the refresh tokens set.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Gets the OTP verification codes set.</summary>
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    /// <summary>Gets the navigation menu items set.</summary>
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    /// <summary>Gets the workspaces set.</summary>
    public DbSet<Workspace> Workspaces => Set<Workspace>();

    /// <summary>Gets the role menu item visibility mappings set.</summary>
    public DbSet<RoleMenuItem> RoleMenuItems => Set<RoleMenuItem>();

    /// <summary>Gets the tenant permission entitlements set.</summary>
    public DbSet<TenantPermission> TenantPermissions => Set<TenantPermission>();

    /// <summary>Gets the tenant settings set.</summary>
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();

    /// <summary>Gets the custom tenant domains set.</summary>
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();

    /// <summary>Gets the tenant and admin menu overrides set.</summary>
    public DbSet<TenantMenuOverride> TenantMenuOverrides => Set<TenantMenuOverride>();

    // Customization System

    /// <summary>Gets the platform-wide system settings set.</summary>
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();

    /// <summary>Gets the login themes marketplace catalog set.</summary>
    public DbSet<LoginTheme> LoginThemes => Set<LoginTheme>();

    /// <summary>Gets the settings change audit log set.</summary>
    public DbSet<SettingsAuditLog> SettingsAuditLogs => Set<SettingsAuditLog>();

    // Theme Marketplace

    /// <summary>Gets the administrator login theme favorites set.</summary>
    public DbSet<TenantThemeFavorite> TenantThemeFavorites => Set<TenantThemeFavorite>();

    /// <summary>Gets the login theme application history log set.</summary>
    public DbSet<ThemeApplyLog> ThemeApplyLogs => Set<ThemeApplyLog>();

    /// <summary>Gets the login theme purchases set.</summary>
    public DbSet<LoginThemePurchase> LoginThemePurchases => Set<LoginThemePurchase>();

    // Dashboard Builder & Workspace Pinning

    /// <summary>Gets the dashboard layout presets set.</summary>
    public DbSet<DashboardPreset> DashboardPresets => Set<DashboardPreset>();

    /// <summary>Gets the pinned workspaces per administrator set.</summary>
    public DbSet<AdminWorkspacePin> AdminWorkspacePins => Set<AdminWorkspacePin>();

    /// <summary>Gets the per-role workspace start-page entry policies set.</summary>
    public DbSet<RoleWorkspaceEntryPolicy> RoleWorkspaceEntryPolicies =>
        Set<RoleWorkspaceEntryPolicy>();

    /// <summary>Gets the per-admin context-scoped workspace start-page preferences set.</summary>
    public DbSet<AdminWorkspaceEntryPreference> AdminWorkspaceEntryPreferences =>
        Set<AdminWorkspaceEntryPreference>();

    // User Groups

    /// <summary>Gets the user groups set.</summary>
    public DbSet<UserGroup> UserGroups => Set<UserGroup>();

    /// <summary>Gets the administrator user group memberships set.</summary>
    public DbSet<AdminUserGroup> AdminUserGroups => Set<AdminUserGroup>();

    /// <summary>Gets the user group role assignments set.</summary>
    public DbSet<UserGroupRole> UserGroupRoles => Set<UserGroupRole>();

    /// <summary>Gets the user group field restrictions set.</summary>
    public DbSet<UserGroupRestriction> UserGroupRestrictions => Set<UserGroupRestriction>();

    // Audit & Notification

    /// <summary>Gets the security audit logs set.</summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>Gets the persisted user notifications set.</summary>
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();

    /// <summary>Gets the user notification preferences set.</summary>
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    /// <summary>Gets the durable notification dispatch idempotency records set.</summary>
    public DbSet<NotificationDispatchRecord> NotificationDispatchRecords =>
        Set<NotificationDispatchRecord>();

    // Unified Identity System

    /// <summary>Gets the linked external SSO login mappings set.</summary>
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    /// <summary>Gets the configured external identity providers set.</summary>
    public DbSet<IdentityProvider> IdentityProviders => Set<IdentityProvider>();

    /// <summary>Gets the registered OAuth2/OIDC applications set.</summary>
    public DbSet<OAuthApplication> OAuthApplications => Set<OAuthApplication>();

    // Passkey / QR Login / Signup

    /// <summary>Gets the FIDO2 administrator passkeys set.</summary>
    public DbSet<AdminPasskey> AdminPasskeys => Set<AdminPasskey>();

    /// <summary>Gets the active WebAuthn challenges set.</summary>
    public DbSet<WebAuthnChallenge> WebAuthnChallenges => Set<WebAuthnChallenge>();

    /// <summary>Gets the ephemeral QR login sessions set.</summary>
    public DbSet<QrLoginSession> QrLoginSessions => Set<QrLoginSession>();

    /// <summary>Gets the self-service tenant signup sessions set.</summary>
    public DbSet<SignupSession> SignupSessions => Set<SignupSession>();

    // Identity Context Extensions & Sovereign Account

    /// <summary>Gets the tenant memberships set.</summary>
    public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();

    /// <summary>Gets the scope grants set.</summary>
    public DbSet<ScopeGrant> ScopeGrants => Set<ScopeGrant>();

    /// <summary>Gets the operational scope grants set.</summary>
    public DbSet<OperationalScopeGrant> OperationalScopeGrants => Set<OperationalScopeGrant>();

    /// <summary>Gets the trusted device registrations set.</summary>
    public DbSet<DeviceRegistration> DeviceRegistrations => Set<DeviceRegistration>();

    /// <summary>Gets the personal access tokens set.</summary>
    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();

    /// <summary>Gets the administrator security posture profiles set.</summary>
    public DbSet<AdminSecurityProfile> AdminSecurityProfiles => Set<AdminSecurityProfile>();

    /// <summary>Gets the administrator workspace preferences set.</summary>
    public DbSet<AdminPreference> AdminPreferences => Set<AdminPreference>();

    /// <summary>Gets the administrator delegation grants set.</summary>
    public DbSet<AdminDelegation> AdminDelegations => Set<AdminDelegation>();

    /// <summary>Gets the salted password history records set.</summary>
    public DbSet<PasswordHistory> PasswordHistories => Set<PasswordHistory>();

    /// <summary>Gets the password reset and grant tokens set.</summary>
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
}
