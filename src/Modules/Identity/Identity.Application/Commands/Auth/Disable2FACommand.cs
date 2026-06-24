using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for disable2 f a command.
/// Contains fields such as AdminId.
/// </summary>
public sealed record Disable2FACommand(Guid AdminId, string Password, string TwoFactorCode)
    : ICommand<bool>;
