using Core.Application.Messaging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Disables 2FA for User. Requires password for confirmation.
/// </summary>
public record DisableUser2FACommand(Guid UserId, string Password) : ICommand<bool>;
