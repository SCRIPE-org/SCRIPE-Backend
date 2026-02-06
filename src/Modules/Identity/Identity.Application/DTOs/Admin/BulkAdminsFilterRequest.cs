namespace Identity.Application.DTOs.Admin;

public sealed record BulkAdminsFilterRequest(
    string? TenantId = null,
    string? Search = null, 
    bool? IsActive = null
);
