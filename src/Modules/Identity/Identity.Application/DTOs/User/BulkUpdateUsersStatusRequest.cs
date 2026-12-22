using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for bulk updating admin status
/// </summary>
public sealed record BulkUpdateUsersStatusRequest(
    [Required] bool IsActive,
    IEnumerable<Guid>? Ids = null,
    string? Search = null,
    bool? CurrentStatus = null
);
