using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Linked contact summary item within an Account 360 response.
/// </summary>
public sealed record CrmAccountContactItemDto(
    string Id,
    string PersonContactId,
    string FullNameEn,
    string? FullNameAr,
    string? JobTitle,
    string? Department,
    string? Email,
    string? Phone
);
