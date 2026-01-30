using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to soft-delete a menu item.
/// </summary>
public sealed record DeleteMenuItemCommand(Guid Id) : ICommand;
