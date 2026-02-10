using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to create a new menu item.
/// </summary>
public sealed record CreateMenuItemCommand(
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    string? Resource,
    string? TenantScopeJson,
    string? FeatureFlag
) : ICommand<Guid>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "Menu";
}
