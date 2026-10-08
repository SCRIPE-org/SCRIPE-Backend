using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Full lead detail for the admin detail panel.</summary>
/// <summary>
/// Represents the PlatformLeadResponse type.
/// </summary>
public sealed record PlatformLeadResponse(
    string Id,
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    string? EditionKey,
    string? Message,
    string Status,
    string Source,
    DateTime RequestedAt,
    DateTime? ModifiedAt,
    DateTime? ConvertedAt,
    string? ConvertedToTenantId,
    Guid? AssignedToAdminId,
    string? Notes,
    // â”€â”€ Discovery Intelligence â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    string? BusinessType,
    string? TeamSize,
    string? PrimaryPriority
);

/// <summary>Lightweight list item for the admin lead table.</summary>
/// <summary>
/// Represents the PlatformLeadListResponse type.
/// </summary>
public sealed record PlatformLeadListResponse(
    string Id,
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    string? EditionKey,
    string Status,
    string Source,
    DateTime RequestedAt,
    // â”€â”€ Discovery Intelligence (for table tags) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    string? BusinessType,
    string? TeamSize,
    string? PrimaryPriority
);
