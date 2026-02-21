namespace Identity.Application.DTOs.Role;

public sealed record BulkRolesFilterRequest(string? TenantId = null, string? Search = null);
