using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Per-tenant/per-user override for menu items.
/// Allows customization of menu names, order, parent, and visibility
/// at two scope levels: User (personal) and Tenant (organization).
///
/// Resolution order (highest priority wins):
///   1. User override (AdminId = current user)
///   2. Tenant override (TenantId = my tenant)
///   3. Base MenuItem definition (fallback)
/// </summary>
public class TenantMenuOverride : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>
    /// The base menu item being overridden.
    /// </summary>
    public Guid MenuItemId { get; set; }

    /// <summary>
    /// Tenant that owns this override.
    /// Required for Tenant scope. Null for User scope.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Admin who created this override.
    /// Only set when Scope = User (personal customization).
    /// Null for Tenant scope.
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

    /// <summary>Navigation property to the overridden menu item.</summary>
    public virtual MenuItem MenuItem { get; set; } = null!;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
