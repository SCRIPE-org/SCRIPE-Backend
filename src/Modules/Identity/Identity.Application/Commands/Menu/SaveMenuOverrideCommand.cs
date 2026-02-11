using Core.Application.Messaging;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to save (upsert) a menu override for a specific scope.
/// TenantId/AdminId are auto-populated from the current user's JWT.
/// </summary>
public sealed record SaveMenuOverrideCommand(
    Guid MenuItemId,
    MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    Guid? ParentMenuItemIdOverride,
    bool IsHidden
) : ICommand<Guid>;
