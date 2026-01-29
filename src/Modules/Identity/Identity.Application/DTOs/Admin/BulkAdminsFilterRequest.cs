namespace Identity.Application.DTOs.Admin;

public sealed record BulkAdminsFilterRequest(
    string? Search = null,
    bool? IsActive = null
);
