namespace Contacts.Application.DTOs;

/// <summary>
/// ContactPoint detail response DTO
/// </summary>
public sealed record ContactPointResponse(
    string Id,
    string ContactId,
    string Type,
    string? Value,
    bool IsPrimary,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
