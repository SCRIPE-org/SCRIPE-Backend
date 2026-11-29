using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for setting roles on a user group.
/// </summary>
public sealed record SetGroupRolesRequest([Required] IReadOnlyList<string> RoleIds)
{
    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }
}
