using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Per-tenant/per-user override for menu items.
/// Allows customization of menu names, order, parent, and visibility
/// at three scope levels: User, Tenant, TenantAndChildren.
///
/// Resolution order (highest priority wins):
///   1. User override (AdminId = current user)
///   2. Tenant override (TenantId = my tenant, Scope = Tenant)
///   3. TenantAndChildren override (walk parent chain)
///   4. Base MenuItem definition (fallback)
/// </summary>
public class TenantMenuOverride : AuditableEntity<Guid>
{
    /// <summary>
    /// The base menu item being overridden.
    /// </summary>
    public Guid MenuItemId { get; set; }

    /// <summary>
    /// Tenant that owns this override.
    /// Required for Tenant and TenantAndChildren scopes.
    /// Also set for User scope (to identify which tenant's admin).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Admin who created this override.
    /// Only set when Scope = User (personal customization).
    /// Null for Tenant and TenantAndChildren scopes.
    /// </summary>
    public Guid? AdminId { get; set; }

    /// <summary>
    /// The scope level of this override.
    /// </summary>
    public MenuOverrideScope Scope { get; set; }

    // ── Override Fields ─────────────────────────────────────

    /// <summary>
    /// Override English name. Null = use base MenuItem.NameEn.
    /// </summary>
    [MaxLength(200)]
    public string? NameEnOverride { get; set; }

    /// <summary>
    /// Override Arabic name. Null = use base MenuItem.NameAr.
    /// </summary>
    [MaxLength(200)]
    public string? NameArOverride { get; set; }

    /// <summary>
    /// Override display order. Null = use base MenuItem.Order.
    /// </summary>
    public int? OrderOverride { get; set; }

    /// <summary>
    /// Override parent menu item. Null = use base MenuItem.ParentMenuItemId.
    /// Allows per-tenant menu restructuring.
    /// </summary>
    public Guid? ParentMenuItemIdOverride { get; set; }

    /// <summary>
    /// Whether this menu item is hidden for this scope.
    /// False = not hidden (show normally).
    /// </summary>
    public bool IsHidden { get; set; }

    // ── Navigation Properties ───────────────────────────────

    public virtual MenuItem MenuItem { get; set; } = null!;
}
