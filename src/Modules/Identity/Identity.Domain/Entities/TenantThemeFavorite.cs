using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Tracks per-admin theme favorites in the marketplace.
/// Allows admins to bookmark themes they're interested in.
/// </summary>
public class TenantThemeFavorite : AuditableEntity<Guid>
{
    /// <summary>
    /// The tenant the admin belongs to.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// The admin who favorited the theme.
    /// </summary>
    public Guid AdminId { get; set; }

    /// <summary>
    /// The theme that was favorited.
    /// </summary>
    public Guid LoginThemeId { get; set; }

    /// <summary>
    /// When the theme was favorited.
    /// </summary>
    public DateTime FavoritedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Navigation property to the administrator who favorited the theme.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Navigation property to the favorited login theme.</summary>
    public virtual LoginTheme? LoginTheme { get; set; }
}
