namespace PartyKernel.Application.DTOs;

/// <summary>
/// Party detail response DTO
/// </summary>
public sealed record PartyResponse(
    string Id,
    string Type,
    string DisplayName,
    string? LinkedAdminId,
    string? LinkedCustomerAccountId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
