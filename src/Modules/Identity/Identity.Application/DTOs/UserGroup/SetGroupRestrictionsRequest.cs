using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for setting restrictions on a user group.
/// </summary>
public sealed record SetGroupRestrictionsRequest(
    [Required] IReadOnlyList<GroupRestrictionDto> Restrictions
)
{
    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }
}
