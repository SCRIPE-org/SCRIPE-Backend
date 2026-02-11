using Core.Application.Messaging;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to save (upsert) a menu override for a specific scope.
/// Creates a new override or updates an existing one.
/// </summary>
public sealed record SaveMenuOverrideCommand(
    Guid MenuItemId,
    Guid? TenantId,
    Guid? AdminId,
    MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    Guid? ParentMenuItemIdOverride,
    bool IsHidden
) : ICommand<Guid>;
