using System.Security.Claims;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// Clean 9-Page B2B Enterprise Account Console controller (/api/v1/account/*).
/// Self-service personal profile, security, sessions, audit activity, RBAC governance,
/// organization plan/quotas, workstation preferences, live notifications, and API/SSO integrations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account")]
[OperationalUserOnly]
[RejectPatAuth]
[BelongsToModule("Identity")]
[API.Filters.Resource("account")]
[EnableRateLimiting("per-user")]
public sealed partial class AccountController : ControllerBase
{
    private readonly ISender _sender;
    private readonly ICurrentUser _currentUser;
    private readonly IOptions<BrandingSettings>? _brandingOptions;
    private readonly IWebHostEnvironment? _hostEnvironment;

    /// <summary>
    /// Initializes a new instance of <see cref="AccountController"/>.
    /// </summary>
    public AccountController(
        ISender sender,
        ICurrentUser currentUser,
        IOptions<BrandingSettings>? brandingOptions = null,
        IWebHostEnvironment? hostEnvironment = null
    )
    {
        _sender = sender;
        _currentUser = currentUser;
        _brandingOptions = brandingOptions;
        _hostEnvironment = hostEnvironment;
    }

    private bool TryGetUserId(out Guid userId)
    {
        if (_currentUser.Id is Guid cid && cid != Guid.Empty)
        {
            userId = cid;
            return true;
        }

        var raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(raw, out userId);
    }

    private bool IsPatAuthentication() =>
        string.Equals(
            HttpContext?.User?.FindFirst("auth_method")?.Value,
            "pat",
            StringComparison.OrdinalIgnoreCase
        );

    private async Task<IActionResult> SendResult<T>(
        IRequest<Result<T>> request,
        CancellationToken ct
    )
    {
        if (IsPatAuthentication())
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    error = "Personal Access Tokens are not permitted on Account Console endpoints.",
                }
            );

        var result = await _sender.Send(request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    private async Task<IActionResult> SendIdempotentResult<T>(
        IRequest<Result<T>> request,
        CancellationToken ct
    )
    {
        if (IsPatAuthentication())
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    error = "Personal Access Tokens are not permitted on Account Console endpoints.",
                }
            );

        var result = await _sender.Send(request, ct);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Retrieves aggregated Account Console context, telemetry HUD, and workstation settings.
    /// </summary>
    [HttpGet("context")]
    [ProducesResponseType(typeof(AccountContextDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetContext(CancellationToken ct) =>
        SendResult(new GetAccountContextQuery(), ct);

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    private sealed class RejectPatAuthAttribute : Attribute, IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var authMethod = context.HttpContext.User?.FindFirst("auth_method")?.Value;
            if (string.Equals(authMethod, "pat", StringComparison.OrdinalIgnoreCase))
            {
                context.Result = new ObjectResult(
                    new
                    {
                        error = "Personal Access Tokens are not permitted on Sovereign Account Console endpoints.",
                    }
                )
                {
                    StatusCode = StatusCodes.Status403Forbidden,
                };
            }

            return Task.CompletedTask;
        }
    }
}
