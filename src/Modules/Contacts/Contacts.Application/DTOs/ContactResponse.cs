namespace Contacts.Application.DTOs;

/// <summary>
/// Contact detail response DTO
/// </summary>
public sealed record ContactResponse(
    string Id,
    string Type,
    string DisplayName,
    string? LinkedUserId,
    string? LinkedCustomerAccountId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
