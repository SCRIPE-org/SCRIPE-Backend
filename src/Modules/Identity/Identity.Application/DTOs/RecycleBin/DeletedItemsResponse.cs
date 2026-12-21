namespace Identity.Application.DTOs.RecycleBin;

/// <summary>
/// Response containing all soft-deleted items grouped by entity type
/// </summary>
public record DeletedItemsResponse(
    List<DeletedItemDto> Tenants,
    List<DeletedItemDto> Admins,
    List<DeletedItemDto> CustomerAccounts,
    List<DeletedItemDto> Roles,
    List<DeletedItemDto> UserGroups,
    int TotalCount
);
