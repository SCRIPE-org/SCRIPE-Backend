namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for partial admin update (PATCH)
/// </summary>
public sealed record PatchAdminRequest(
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? Email = null,
    string? Notes = null,
    bool? IsActive = null
);
