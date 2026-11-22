using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Role-level start page policy inside a specific <see cref="Workspace"/>.
/// Supports both default suggestions (<c>IsEnforced = false</c>, overridable by admins)
/// and locked start-page enforcement (<c>IsEnforced = true</c>, non-SuperAdmin override blocked).
/// </summary>
public class RoleWorkspaceEntryPolicy : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>Identifier of the role defining this workspace entry policy.</summary>
    public Guid RoleId { get; set; }

    /// <summary>Identifier of the target workspace governed by this policy.</summary>
    public Guid WorkspaceId { get; set; }

    /// <summary>Identifier of the authorized leaf <see cref="MenuItem"/> used as the workspace start page.</summary>
    public Guid MenuItemId { get; set; }

    /// <summary>
    /// When <c>true</c>, non-SuperAdmin holders cannot override this workspace start page via personal preferences.
    /// When <c>false</c>, serves as a Tier 3 role-suggested default when no personal override is saved.
    /// </summary>
    public bool IsEnforced { get; set; }

    /// <summary>Portable optimistic concurrency token across SQL Server, PostgreSQL, and Oracle.</summary>
    [MaxLength(16)]
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Navigation property to the owning role.</summary>
    public virtual Role? Role { get; set; }

    /// <summary>Navigation property to the target workspace.</summary>
    public virtual Workspace? Workspace { get; set; }

    /// <summary>Navigation property to the configured leaf menu item.</summary>
    public virtual MenuItem? MenuItem { get; set; }

    /// <summary>
    /// Creates a new <see cref="RoleWorkspaceEntryPolicy"/> instance.
    /// </summary>
    public static RoleWorkspaceEntryPolicy Create(
        Guid roleId,
        Guid workspaceId,
        Guid menuItemId,
        bool isEnforced
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            RoleId = roleId,
            WorkspaceId = workspaceId,
            MenuItemId = menuItemId,
            IsEnforced = isEnforced,
            IsActive = true,
            IsDeleted = false,
        };

    /// <summary>
    /// Updates the target menu item and enforcement mode on an active policy and advances concurrency state.
    /// </summary>
    public void Update(Guid menuItemId, bool isEnforced)
    {
        MenuItemId = menuItemId;
        IsEnforced = isEnforced;
        AdvanceRowVersion();
    }

    /// <summary>
    /// Reactivates a previously soft-deleted policy in-place so the unfiltered unique index
    /// <c>UX_ROLE_WS_ENTRY_POL</c> on <c>(RoleId, WorkspaceId)</c> is respected without constraint violations.
    /// </summary>
    public void Reactivate(Guid menuItemId, bool isEnforced)
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        IsActive = true;
        MenuItemId = menuItemId;
        IsEnforced = isEnforced;
        AdvanceRowVersion();
    }

    /// <summary>Advances the optimistic concurrency token on mutation.</summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
