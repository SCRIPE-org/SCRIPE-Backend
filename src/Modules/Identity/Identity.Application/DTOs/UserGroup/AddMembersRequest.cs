using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for adding members to a user group.
/// </summary>
public sealed record AddMembersRequest([Required] IReadOnlyList<string> AdminIds);
