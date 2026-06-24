namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Data transfer object representing a bulk admins filter request.
/// </summary>
public sealed record BulkAdminsFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null
);
