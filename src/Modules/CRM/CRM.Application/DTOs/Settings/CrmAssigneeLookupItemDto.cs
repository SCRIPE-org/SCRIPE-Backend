namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Encrypted tenant-scoped user/admin or organizational team lookup item for CRM assignment and follow-up pickers.
/// </summary>
public sealed record CrmAssigneeLookupItemDto(
    string Id,
    string Kind,
    string DisplayName,
    string? Subtitle
);
