using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to delete a menu override by its ID.
/// </summary>
public sealed record DeleteMenuOverrideCommand(Guid Id) : ICommand;
