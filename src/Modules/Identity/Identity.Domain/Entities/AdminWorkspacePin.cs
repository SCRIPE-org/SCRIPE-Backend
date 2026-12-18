namespace Identity.Domain.Entities;

/// <summary>
/// Represents a workspace that an admin has pinned to their primary navigation rail.
///
/// Each row = one admin + one workspace pin, scoped to a specific tenant context.
/// Pinned workspaces are displayed in the primary rail below the MODULES divider,
/// ordered by <see cref="SortOrder"/> (ascending).
///
/// Platform admins pin Admin and Module workspaces they care about.
/// Tenant admins pin Module workspaces they actively use.
///
/// Default seeding: when an admin first fetches workspaces, their admin workspace is auto-pinned
/// via BootstrapAdminPinsCommand (idempotent, race-condition safe).
///
/// ── Architecture Note ──────────────────────────────────────────────────────────
/// This entity extends <see cref="AuditableEntity{TId}"/> (<see cref="Core.Domain.Primitives.ISoftDeletable"/>),
/// so <c>DbContext.Remove(pin)</c> is converted to a soft delete (<c>IsDeleted = true</c>,
/// <c>DeletedAt</c>, <c>DeletedBy</c>) by <c>BaseDbContext.HandleAuditableEntities</c>.
///
/// Because <c>(AdminId, TenantId, WorkspaceId)</c> carries an unfiltered unique index:
///   • Active-pin reads filter <c>!p.IsDeleted</c> at the repository level.
///   • <c>HasAnyPinsAsync</c> checks all rows (including soft-deleted) so unpinning the
///     last workspace does not trigger <c>BootstrapAdminPinsCommand</c> on the next login.
///   • Re-pinning a previously unpinned workspace loads the row via
///     <c>GetIncludingDeletedAsync</c> and restores it in place via <see cref="Reactivate(int)"/>.
/// ───────────────────────────────────────────────────────────────────────────────
/// </summary>
public class AdminWorkspacePin : AuditableEntity<Guid>
{
    private AdminWorkspacePin() { }

    /// <summary>The admin who owns this pin.</summary>
    public Guid AdminId { get; private set; }

    /// <summary>
    /// The tenant context this pin belongs to.
    /// null = platform-level pin (admin is NOT drilled into any tenant).
    /// GUID = tenant-specific pin (admin is drilled into / belongs to that tenant).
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
    /// <summary>Navigation property to the administrator who created this pin.</summary>
    public virtual Admin Admin { get; private set; } = default!;

    /// <summary>Navigation property to the pinned workspace.</summary>
    public virtual Workspace Workspace { get; private set; } = default!;

    // ── Factory ──────────────────────────────────────────────────────────

    /// <summary>Creates a new pinned workspace entry for an administrator in a tenant context.</summary>
    public static AdminWorkspacePin Create(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        int sortOrder = 0
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            WorkspaceId = workspaceId,
            SortOrder = sortOrder,
            PinnedAt = DateTime.UtcNow,
        };

    /// <summary>
    /// Creates an explicitly soft-deleted pin marker recording that a fresh administrator
    /// intentionally unpinned the virtual default workspace without writing during GET.
    /// </summary>
    public static AdminWorkspacePin CreateUnpinned(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        Guid? deletedBy = null
    )
    {
        var now = DateTime.UtcNow;
        return new AdminWorkspacePin
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            WorkspaceId = workspaceId,
            SortOrder = 0,
            PinnedAt = now,
            IsDeleted = true,
            DeletedAt = now,
            DeletedBy = deletedBy ?? adminId,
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
