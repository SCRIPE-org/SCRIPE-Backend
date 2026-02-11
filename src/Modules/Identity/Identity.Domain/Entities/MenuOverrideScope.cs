using System.Text.Json.Serialization;

namespace Identity.Domain.Entities;

/// <summary>
/// Scope level for tenant menu overrides.
/// Determines who sees the override.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MenuOverrideScope
{
    /// <summary>
    /// Only the specific admin sees this override.
    /// Requires: menus.customize
    /// </summary>
    User = 0,

    /// <summary>
    /// All admins in the specific tenant see this override.
    /// Requires: menus.customize_tenant
    /// </summary>
    Tenant = 1,

    /// <summary>
    /// All admins in the tenant AND its child tenants see this override.
    /// Requires: menus.customize_global
    /// </summary>
    TenantAndChildren = 2,
}
