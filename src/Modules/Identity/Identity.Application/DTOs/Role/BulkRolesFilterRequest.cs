namespace Identity.Application.DTOs.Role;

/// <summary>
/// Defines utility methods and parameters for the Bulk Roles Filter Request component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkRolesFilterRequest(string? TenantId = null, string? Search = null);
