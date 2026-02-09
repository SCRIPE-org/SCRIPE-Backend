using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// RoleMenuItem entity - controls per-role menu visibility.
/// When IsVisible is true, the menu item is explicitly shown for this role.
/// When IsVisible is false, it is explicitly hidden (overrides auto-inherit).
/// If no RoleMenuItem exists for a menu item, auto-inherit by permission applies.
/// </summary>
public class RoleMenuItem
{
    public Guid RoleId { get; set; }
    public Guid MenuItemId { get; set; }

    /// <summary>
    /// Whether this menu item is explicitly visible or hidden for this role.
    /// </summary>
    public bool IsVisible { get; set; }

    // Navigation properties
    public virtual Role Role { get; set; } = null!;
    public virtual MenuItem MenuItem { get; set; } = null!;
}
