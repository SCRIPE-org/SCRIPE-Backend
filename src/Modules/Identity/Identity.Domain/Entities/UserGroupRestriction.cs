using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// UserGroupRestriction entity - PURE DATA CLASS.
/// Defines group-level field restrictions that are additive with role-level restrictions.
/// When merged, group restrictions UNION with role restrictions (never override/reduce).
/// </summary>
public class UserGroupRestriction : AuditableEntity<Guid>
{
    /// <summary>Identifier of the owning user group.</summary>
    public Guid UserGroupId { get; set; }

    /// <summary>
    /// The permission resource code (e.g., "admins", "users", "employees").
    /// Matched case-insensitively during restriction merging.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string PermissionCode { get; set; } = null!;

    /// <summary>
    /// JSON array of field names to restrict (e.g., ["salary","ssn","bankAccount"]).
    /// These fields will be nullified in API responses for group members.
    /// </summary>
    [Required]
    [MaxLength(2000)]
    public string RestrictedFieldsJson { get; set; } = null!;

    // Navigation
    /// <summary>Navigation property to the owning user group.</summary>
    public virtual UserGroup UserGroup { get; set; } = null!;
}
