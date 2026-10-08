namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for user details (GET)
/// </summary>
/// <example>
/// {
///   "id": "U2FsdGVkX1+...",
///   "username": "jdoe",
///   "firstName": "John",
///   "lastName": "Doe",
///   "email": "john.doe@example.com",
///   "isActive": true
/// }
/// </example>
/// <summary>
/// Represents the UserResponse type.
/// </summary>
public sealed record UserResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? MiddleName,
    string? Email,
    bool IsEmailVerified,
    string? PhoneNumber,
    bool IsPhoneVerified,
    DateTime? BirthDate,
    int? Gender,
    string? ImageUrl,
    string? Country,
    string? Government,
    string? City,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt
);
