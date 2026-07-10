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
    DateTime? ModifiedAt,
    DateTime? ConvertedAt,
    string? ConvertedToTenantId,
    Guid? AssignedToAdminId,
    string? Notes,
    // ── Discovery Intelligence ──────────────────────────────────────────────
    string? BusinessType,
    string? TeamSize,
    string? PrimaryPriority
);

/// <summary>Lightweight list item for the admin lead table.</summary>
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
    // ── Discovery Intelligence (for table tags) ─────────────────────────────
    string? BusinessType,
    string? TeamSize,
    string? PrimaryPriority
);
