using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for confirm2 f a command.
/// Contains fields such as AdminId, Code.
/// </summary>
public sealed record Confirm2FACommand(
    Guid AdminId,
    string Code
) : ICommand<bool>;
