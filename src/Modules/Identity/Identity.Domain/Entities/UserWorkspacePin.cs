namespace Identity.Domain.Entities;

/// <summary>
/// Represents a workspace that a user has pinned to their primary navigation rail.
///
/// Each row = one user + one workspace pin, scoped to a specific tenant context.
/// Pinned workspaces are displayed in the primary rail below the MODULES divider,
/// ordered by <see cref="SortOrder"/> (ascending).
///
/// Platform users pin User and Module workspaces they care about.
/// Tenant users pin Module workspaces they actively use.
///
/// ── Architecture Note ──────────────────────────────────────────────────────────
/// This entity extends <see cref="AuditableEntity{TId}"/> (<see cref="Core.Domain.Primitives.ISoftDeletable"/>),
/// so <c>DbContext.Remove(pin)</c> is converted to a soft delete (<c>IsDeleted = true</c>,
/// <c>DeletedAt</c>, <c>DeletedBy</c>) by <c>BaseDbContext.HandleAuditableEntities</c>.
///
/// Because <c>(UserId, TenantId, WorkspaceId)</c> carries an unfiltered unique index:
///   • Active-pin reads filter <c>!p.IsDeleted</c> at the repository level.
///   • <c>HasAnyPinsAsync</c> checks all rows (including soft-deleted) to track whether a user
///     has ever explicitly configured workspace pins.
///   • Re-pinning a previously unpinned workspace loads the row via
///     <c>GetIncludingDeletedAsync</c> and restores it in place via <see cref="Reactivate(int)"/>.
/// ───────────────────────────────────────────────────────────────────────────────
/// </summary>
public class UserWorkspacePin : AuditableEntity<Guid>
{
    private UserWorkspacePin() { }

    /// <summary>The user who owns this pin.</summary>
    public Guid UserId { get; private set; }

    /// <summary>
    /// The tenant context this pin belongs to.
    /// null = platform-level pin (user is NOT drilled into any tenant).
    /// GUID = tenant-specific pin (user is drilled into / belongs to that tenant).
    /// Pins are isolated per-context: switching tenants shows a different pin set.
    /// </summary>
    public Guid? TenantId { get; private set; }

    /// <summary>The pinned workspace.</summary>
    public Guid WorkspaceId { get; private set; }

    /// <summary>
    /// Display order in the primary rail (ascending).
    /// Lower values appear first. Gaps are allowed (no need for sequential).
    /// </summary>
    public int SortOrder { get; private set; }

    /// <summary>When the pin was created.</summary>
    public DateTime PinnedAt { get; private set; }

    // Navigation properties
    /// <summary>Navigation property to the operator who created this pin.</summary>
    public virtual global::Identity.Domain.Entities.User User { get; private set; } = default!;

    /// <summary>Navigation property to the pinned workspace.</summary>
    public virtual Workspace Workspace { get; private set; } = default!;

    // ── Factory ──────────────────────────────────────────────────────────

    /// <summary>Creates a new pinned workspace entry for an operator in a tenant context.</summary>
    public static UserWorkspacePin Create(
        Guid userId,
        Guid? tenantId,
        Guid workspaceId,
        int sortOrder = 0
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            WorkspaceId = workspaceId,
            SortOrder = sortOrder,
            PinnedAt = DateTime.UtcNow,
        };

    /// <summary>
    /// Creates an explicitly soft-deleted pin marker recording that a fresh operator
    /// intentionally unpinned the virtual default workspace without writing during GET.
    /// </summary>
    public static UserWorkspacePin CreateUnpinned(
        Guid userId,
        Guid? tenantId,
        Guid workspaceId,
        Guid? deletedBy = null
    )
    {
        var now = DateTime.UtcNow;
        return new UserWorkspacePin
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            WorkspaceId = workspaceId,
            SortOrder = 0,
            PinnedAt = now,
            IsDeleted = true,
            DeletedAt = now,
            DeletedBy = deletedBy ?? userId,
        };
    }

    // ── Mutators ─────────────────────────────────────────────────────────

    /// <summary>Updates the display sort order for this workspace pin.</summary>
    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;

    /// <summary>
    /// Reactivates a previously soft-deleted workspace pin with a new sort order and timestamp.
    /// </summary>
    public void Reactivate(int sortOrder)
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        SetSortOrder(sortOrder);
        PinnedAt = DateTime.UtcNow;
    }
}
