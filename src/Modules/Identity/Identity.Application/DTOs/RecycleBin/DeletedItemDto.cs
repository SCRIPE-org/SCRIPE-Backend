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
