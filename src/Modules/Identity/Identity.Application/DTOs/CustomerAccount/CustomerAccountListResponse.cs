namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Response DTO for customer account list (GET list)
/// </summary>
public sealed record CustomerAccountListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    bool IsActive
);
