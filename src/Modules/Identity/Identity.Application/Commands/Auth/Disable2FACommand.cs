using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to disable 2FA for an admin account.
/// </summary>
public sealed record Disable2FACommand(Guid AdminId, string Password, string TwoFactorCode)
    : IRequest<Result<bool>>;
