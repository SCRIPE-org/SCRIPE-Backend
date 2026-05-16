using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Impersonate an admin command.
/// Returns full TokenResponse (access + refresh) for CookieAuthMiddleware compatibility.
/// Client IP and DeviceInfo are auto-populated from ICurrentUser (HttpContext).
/// </summary>
public sealed record ImpersonateAdminCommand(string AdminId)
    : IRequest<Result<TokenResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Impersonation.Enabled";
}
