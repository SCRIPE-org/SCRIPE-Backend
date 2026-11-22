using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// RoleMenuItem entity — controls per-role menu visibility.
/// Extends AuditableEntity so the AuditableEntityInterceptor captures
/// who changed menu visibility for which role and when.
///
/// When IsVisible is true, the menu item is explicitly shown for this role.
/// When IsVisible is false, it is explicitly hidden (overrides auto-inherit).
/// If no RoleMenuItem exists for a menu item, auto-inherit by permission applies.
/// </summary>
public class RoleMenuItem : AuditableEntity<Guid>
{
    /// <summary>Identifier of the role whose menu visibility is configured.</summary>
    public Guid RoleId { get; set; }

    /// <summary>Identifier of the target menu item.</summary>
    public Guid MenuItemId { get; set; }

    /// <summary>
    /// Whether this menu item is explicitly visible or hidden for this role.
    /// </summary>
    public bool IsVisible { get; set; }

    // Navigation properties
    /// <summary>Navigation property to the associated role.</summary>
    public virtual Role Role { get; set; } = null!;

    /// <summary>Navigation property to the associated menu item.</summary>
    public virtual MenuItem MenuItem { get; set; } = null!;
}
