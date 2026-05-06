using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Identity module's permission provider.
///
/// ARCHITECTURE: This provider wraps the existing PermissionSeeder.GetDefinitions()
/// list and bridges it into the new IModulePermissionProvider DI pattern.
///
/// MIGRATION PATH:
///   Phase A (current): GetIdentityPermissions() returns all Identity-owned permissions.
///   Phase B (future):  Compliance permissions move to CompliancePermissionProvider,
///                      Entitlements permissions move to EntitlementsPermissionProvider,
///                      and this class shrinks to only Identity-owned entries.
///
/// OWNED RESOURCES (Identity module):
///   admins, roles, users, tenants, permissions, menus, customization,
///   audit, analytics, dashboard, security, system-settings, identity-providers,
///   oauth-apps, user-groups, notifications, webhooks, api-keys, messages,
///   login-themes, dashboard-presets
/// </summary>
public sealed class IdentityPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Identity";

    public IReadOnlyList<PermissionDefinition> GetPermissions()
    {
        // Bridge: convert existing PermissionDef records to the new PermissionDefinition type.
        // This ensures zero breaking changes while the new provider architecture is adopted.
        return PermissionSeeder
            .GetIdentityDefinitions()
            .Select(d => new PermissionDefinition(
                Resource: d.Resource,
                Action: d.Action,
                DescriptionEn: d.DescriptionEn,
                DescriptionAr: d.DescriptionAr,
                NameEn: d.NameEn,
                NameAr: d.NameAr,
                Category: d.Category,
                RequiredModule: d.RequiredModule,
                RequiredFeature: d.RequiredFeature
            ))
            .ToList()
            .AsReadOnly();
    }
}
