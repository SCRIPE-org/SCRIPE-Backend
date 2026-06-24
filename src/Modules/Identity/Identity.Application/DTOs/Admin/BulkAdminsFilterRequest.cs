namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Defines utility methods and parameters for the Bulk Admins Filter Request component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkAdminsFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null
);
