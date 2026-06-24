namespace Identity.Application.DTOs.Role;

/// <summary>
/// Data transfer object representing a bulk roles filter request.
/// </summary>
public sealed record BulkRolesFilterRequest(string? TenantId = null, string? Search = null);
