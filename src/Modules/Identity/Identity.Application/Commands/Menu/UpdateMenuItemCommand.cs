using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to update an existing menu item.
/// </summary>
public sealed record UpdateMenuItemCommand(
    Guid Id,
    string Slug,
    string Name,
    string? Href,
    string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    string? Resource,
    string? TenantScopeJson,
    string? FeatureFlag,
    bool IsActive
) : ICommand;
