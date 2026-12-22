namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for partial admin update (PATCH)
/// </summary>
public sealed record PatchUserRequest(
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? Email = null,
    string? Notes = null,
    bool? IsActive = null
);
