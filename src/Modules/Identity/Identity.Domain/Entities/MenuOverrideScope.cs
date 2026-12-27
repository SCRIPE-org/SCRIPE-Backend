using System.Text.Json.Serialization;

namespace Identity.Domain.Entities;

/// <summary>
/// Scope level for menu overrides.
/// Simplified 2-scope model:
///   - User: personal override (only the user sees it)
///   - Tenant: organization override (all users in the tenant see it)
///
/// Super users (no tenant) can only use User scope.
/// To change menus for everyone, super user edits the base menu directly.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MenuOverrideScope
{
    /// <summary>
    /// Only the specific user sees this override (personal).
    /// Requires: menus.customize
    /// </summary>
    User = 0,

    /// <summary>
    /// All users in the specific tenant see this override (organization).
    /// Requires: menus.customize_tenant
    /// </summary>
    Tenant = 1,
}
