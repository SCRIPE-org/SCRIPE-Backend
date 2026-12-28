namespace CRM.Application.DTOs.Settings;

/// <summary>
/// Encrypted tenant CRM assignee. Kind groups operational users and customer accounts as <c>user</c> and teams as <c>team</c>.
/// </summary>
public sealed record CrmAssigneeLookupItemDto(
    string Id,
    string Kind,
    string DisplayName,
    string? Subtitle
);
