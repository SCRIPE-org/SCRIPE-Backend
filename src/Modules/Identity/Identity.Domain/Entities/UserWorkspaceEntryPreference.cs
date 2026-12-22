using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Per-administrator personal start-page preference inside a specific <see cref="Workspace"/>
/// and operating context (<c>"platform"</c> or lowercase tenant GUID <c>"D"</c>).
/// Corresponds to Tier 2 of the 6-tier per-workspace entry resolution hierarchy.
/// </summary>
public class UserWorkspaceEntryPreference : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>Context key constant representing the platform-level operational context.</summary>
    public const string PlatformContextKey = "platform";

    /// <summary>Identifier of the administrator who owns this personal start-page preference.</summary>
    public Guid AdminId { get; set; }

    /// <summary>
    /// Operating context scope key: <c>"platform"</c> for platform context or lowercase hyphenated
    /// tenant GUID (<c>"D"</c> format) for tenant context. Non-nullable so uniqueness is uniform across DBs.
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string ContextKey { get; set; } = PlatformContextKey;

    /// <summary>Identifier of the target workspace.</summary>
    public Guid WorkspaceId { get; set; }

    /// <summary>Identifier of the chosen authorized leaf <see cref="MenuItem"/> within <see cref="WorkspaceId"/>.</summary>
    public Guid MenuItemId { get; set; }

    /// <summary>Portable optimistic concurrency token across SQL Server, PostgreSQL, and Oracle.</summary>
    [MaxLength(16)]
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual global::Identity.Domain.Entities.User? Admin { get; set; }

    /// <summary>Navigation property to the target workspace.</summary>
    public virtual Workspace? Workspace { get; set; }

    /// <summary>Navigation property to the chosen leaf menu item.</summary>
    public virtual MenuItem? MenuItem { get; set; }

    /// <summary>
    /// Normalizes a tenant context identifier to <c>"platform"</c> or lowercase <c>"D"</c> GUID string.
    /// </summary>
    public static string NormalizeContextKey(Guid? tenantId) =>
        tenantId.HasValue ? tenantId.Value.ToString("D").ToLowerInvariant() : PlatformContextKey;

    /// <summary>
    /// Normalizes a raw context key string to canonical <c>"platform"</c> or lowercase <c>"D"</c> GUID format.
    /// </summary>
    public static string NormalizeContextKey(string? contextKey)
    {
        if (string.IsNullOrWhiteSpace(contextKey))
            return PlatformContextKey;

        var trimmed = contextKey.Trim();
        if (string.Equals(trimmed, PlatformContextKey, StringComparison.OrdinalIgnoreCase))
            return PlatformContextKey;

        return Guid.TryParse(trimmed, out var parsed)
            ? parsed.ToString("D").ToLowerInvariant()
            : trimmed.ToLowerInvariant();
    }

    /// <summary>
    /// Creates a new <see cref="AdminWorkspaceEntryPreference"/> instance with normalized context key.
    /// </summary>
    public static UserWorkspaceEntryPreference Create(
        Guid adminId,
        string contextKey,
        Guid workspaceId,
        Guid menuItemId
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            ContextKey = NormalizeContextKey(contextKey),
            WorkspaceId = workspaceId,
            MenuItemId = menuItemId,
            IsActive = true,
            IsDeleted = false,
        };

    /// <summary>
    /// Updates the target menu item on an active preference and advances concurrency state.
    /// </summary>
    public void UpdateMenuItem(Guid menuItemId)
    {
        MenuItemId = menuItemId;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Reactivates a previously soft-deleted preference in-place so the unfiltered unique index
    /// <c>UX_ADMIN_WS_ENTRY_PREF</c> on <c>(AdminId, ContextKey, WorkspaceId)</c> is respected cleanly.
    /// </summary>
    public void Reactivate(Guid menuItemId)
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        IsActive = true;
        MenuItemId = menuItemId;
        AdvanceRowVersion();
    }

    /// <summary>Advances the optimistic concurrency token on mutation.</summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
