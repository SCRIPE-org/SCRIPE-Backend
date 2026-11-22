namespace API.Controllers;

/// <summary>
/// Request DTO for account activation.
/// </summary>
public sealed record ActivateAccountRequest(
    string Token,
    string Password,
    string ConfirmPassword,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    Dictionary<string, object?>? CustomFieldValues = null
);
