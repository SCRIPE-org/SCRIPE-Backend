namespace PartyKernel.Application.DTOs;

/// <summary>
/// Party list response DTO (used in paginated lists)
/// </summary>
public sealed record PartyListResponse(
    string Id,
    string Type,
    string DisplayName,
    string? LinkedAdminId,
    string? LinkedCustomerAccountId,
    DateTime CreatedAt = default,
    DateTime? ModifiedAt = null,
    string? FullName = null,
    string? LegalName = null,
    string? PrimaryPhone = null,
    string? PrimaryEmail = null,
    IReadOnlyList<string>? Roles = null
);
