using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Confirms 2FA setup by verifying the code from the authenticator app.
/// </summary>
public record ConfirmUser2FACommand(Guid UserId, string Code) : IRequest<Result<bool>>;
