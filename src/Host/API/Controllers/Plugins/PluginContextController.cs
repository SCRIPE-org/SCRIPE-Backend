using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Context API — provides tenant/user/feature context to Tier 2 plugins.
/// Tier 2 plugin servers call these endpoints using their plugin API key.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/context")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginContextController(
    ICurrentUser currentUser,
    IFeatureChecker featureChecker,
    IPluginInstallationRepository installationRepo
) : ControllerBase
{
    /// <summary>Get current tenant information for the authenticated plugin</summary>
    [HttpGet("tenant")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantContext(CancellationToken ct)
    {
        var (tenantId, denied) = await ValidatePluginContextAccessAsync(
            PluginRuntimePermissions.ContextRead,
            ct
        );
        if (denied is not null)
            return denied;

        return Ok(new { tenantId });
    }

    /// <summary>Get current user information</summary>
    [HttpGet("user")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserContext(CancellationToken ct)
    {
        var (tenantId, denied) = await ValidatePluginContextAccessAsync(
            PluginRuntimePermissions.ContextRead,
            ct
        );
        if (denied is not null)
            return denied;

        if (currentUser.Id is null || currentUser.Id == Guid.Empty)
            return this.ErrorResult(
                Error.Unauthorized("Plugins.UserContextRequired", "Authenticated user required.")
            );

        return Ok(
            new
            {
                userId = currentUser.Id,
                username = currentUser.Username,
                tenantId,
            }
        );
    }

    /// <summary>Get enabled feature flags for the current tenant (stubbed — resolved by Entitlements)</summary>
    [HttpGet("features")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatures(CancellationToken ct)
    {
        var (_, denied) = await ValidatePluginContextAccessAsync(
            PluginRuntimePermissions.ContextRead,
            ct
        );
        if (denied is not null)
            return denied;

        return Ok(new { features = Array.Empty<string>() });
    }

    private async Task<(Guid? TenantId, IActionResult? Denied)> ValidatePluginContextAccessAsync(
        string requiredPermission,
        CancellationToken ct
    )
    {
        Guid? tenantId = currentUser.ContextTenantId
            ?? currentUser.EffectiveTenantId
            ?? currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return (
                null,
                this.ErrorResult(
                    Error.Unauthorized(
                        "Plugins.TenantContextRequired",
                        "A valid tenant context is required for plugin context requests."
                    )
                )
            );
        }

        if (!await featureChecker.IsEnabledAsync(tenantId.Value, "Plugins.Enabled", ct))
        {
            return (
                null,
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = "Plugins feature is not enabled for this tenant." }
                )
            );
        }

        if (!PluginRuntimePermissions.IsPluginTokenPrincipal(currentUser))
        {
            return (
                null,
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = "A valid plugin-scoped access token is required." }
                )
            );
        }

        var installationId = PluginRuntimePermissions.ResolvePluginInstallationId(currentUser);
        if (installationId is null || installationRepo is null)
        {
            return (
                null,
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = "Plugin installation identity could not be verified." }
                )
            );
        }

        var installation = await installationRepo.GetByIdAsync(installationId.Value, ct);
        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != tenantId.Value
            || installation.Status != InstallationStatus.Active
        )
        {
            return (
                null,
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = "Plugin installation is inactive or invalid." }
                )
            );
        }

        if (!PluginRuntimePermissions.HasGrant(installation, tenantId.Value, requiredPermission))
        {
            return (
                null,
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        error = $"Plugin installation lacks required permission '{requiredPermission}'.",
                    }
                )
            );
        }

        return (tenantId, null);
    }
}
