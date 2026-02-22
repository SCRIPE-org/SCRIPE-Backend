using Core.Application.Abstractions;

namespace Identity.Application.DTOs.RecycleBin;

/// <summary>
/// DTO for a soft-deleted item displayed in the recycle bin
/// </summary>
public record DeletedItemDto(
    string Id,
    string EntityType,
    string Name,
    string? Email,
    string? TenantName,
    DateTime? DeletedAt,
    string? DeletedByName,
    int DaysUntilPermanent
);

/// <summary>
/// Response containing all soft-deleted items grouped by entity type
/// </summary>
public record DeletedItemsResponse(
    List<DeletedItemDto> Tenants,
    List<DeletedItemDto> Admins,
    List<DeletedItemDto> Users,
    List<DeletedItemDto> Roles,
    List<DeletedItemDto> UserGroups,
    int TotalCount
);
