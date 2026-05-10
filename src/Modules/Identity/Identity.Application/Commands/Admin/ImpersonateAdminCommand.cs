using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Impersonate an admin command.
/// Returns full TokenResponse (access + refresh) for CookieAuthMiddleware compatibility.
/// Client IP and DeviceInfo are auto-populated from ICurrentUser (HttpContext).
/// </summary>
public sealed record ImpersonateAdminCommand(string AdminId)
    : ICommand<TokenResponse>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Impersonation.Enabled";
}
