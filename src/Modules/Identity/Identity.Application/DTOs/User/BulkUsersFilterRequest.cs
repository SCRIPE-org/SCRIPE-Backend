namespace Identity.Application.DTOs.User;

/// <summary>
/// Defines utility methods and parameters for the Bulk Admins Filter Request component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkUsersFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null
);
