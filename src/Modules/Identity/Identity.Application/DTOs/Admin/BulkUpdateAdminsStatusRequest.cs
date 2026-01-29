using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for bulk updating admin status
/// </summary>
public sealed record BulkUpdateAdminsStatusRequest(
    [Required] bool IsActive,
    IEnumerable<Guid>? Ids = null,
    string? Search = null,
    bool? CurrentStatus = null
);
