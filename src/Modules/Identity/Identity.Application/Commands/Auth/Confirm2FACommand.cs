using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to confirm 2FA setup by verifying the code from authenticator app.
/// </summary>
public sealed record Confirm2FACommand(
    Guid AdminId,
    string Code
) : IRequest<Result<bool>>;
