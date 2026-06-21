using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Confirms 2FA setup by verifying the code from the authenticator app.
/// </summary>
public sealed record ConfirmUser2FACommand(Guid UserId, string Code) : ICommand<bool>;
