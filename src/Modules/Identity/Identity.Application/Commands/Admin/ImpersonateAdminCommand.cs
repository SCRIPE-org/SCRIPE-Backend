using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Impersonate an admin command
/// </summary>
public sealed record ImpersonateAdminCommand(string AdminId) : ICommand<ImpersonateAdminResponse>;

/// <summary>
/// Response when impersonating an admin
/// </summary>
public sealed record ImpersonateAdminResponse(string Token, string ExpiresAt, string ImpersonatedAdminId);
