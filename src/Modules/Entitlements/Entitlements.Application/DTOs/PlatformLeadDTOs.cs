using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Full lead detail for the admin detail panel.</summary>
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
    DateTime UpdatedAt,
    DateTime? ConvertedAt,
    string? ConvertedToTenantId,
    Guid? AssignedToAdminId,
    string? Notes
);

/// <summary>Lightweight list item for the admin lead table.</summary>
public sealed record PlatformLeadListResponse(
    string Id,
    string CompanyName,
    string ContactName,
    string Email,
    string? EditionKey,
    string Status,
    string Source,
    DateTime RequestedAt
);
