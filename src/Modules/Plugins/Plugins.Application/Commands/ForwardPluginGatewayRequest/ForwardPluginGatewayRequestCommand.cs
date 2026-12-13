using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Plugins;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace Plugins.Application.Commands.ForwardPluginGatewayRequest;

/// <summary>
/// Forwards an authenticated tenant HTTP request to a remote Tier 2 plugin server through the metered gateway.
/// </summary>
[IdempotencyExempt("Pass-through external plugin gateway proxy forwarding")]
public sealed record ForwardPluginGatewayRequestCommand(
    string InstallationId,
    string Path,
    string HttpMethod,
    string? BodyJson,
    IReadOnlyDictionary<string, string> Headers
) : ICommand<PluginGatewayForwardResult>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Plugins.Enabled";
}

/// <summary>Represents the proxied HTTP outcome from the plugin gateway.</summary>
public sealed record PluginGatewayForwardResult(
    int StatusCode,
    string? BodyJson,
    string? ErrorCode,
    string? ErrorMessage
);

/// <summary>Handles <see cref="ForwardPluginGatewayRequestCommand"/>.</summary>
public sealed class ForwardPluginGatewayRequestCommandHandler(
    IPluginGateway gateway,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ILogger<ForwardPluginGatewayRequestCommandHandler> logger
) : IRequestHandler<ForwardPluginGatewayRequestCommand, Result<PluginGatewayForwardResult>>
{
    /// <inheritdoc />
    public async Task<Result<PluginGatewayForwardResult>> Handle(
        ForwardPluginGatewayRequestCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (tenantId is null)
        {
            logger.LogWarning("PluginGateway: Request rejected — no effective tenant ID in JWT.");
            return Result.Failure<PluginGatewayForwardResult>(
                Error.Unauthorized("Plugins.TenantRequired", "Tenant context is required.")
            );
        }

        var pluginsEnabled = await featureChecker.IsEnabledAsync(
            tenantId.Value,
            "Plugins.Enabled",
            ct
        );
        if (!pluginsEnabled)
        {
            logger.LogWarning(
                "PluginGateway: Request rejected — Plugins.Enabled is false for tenant {TenantId}.",
                tenantId.Value
            );
            return Result.Failure<PluginGatewayForwardResult>(
                Error.Forbidden(
                    "Plugins.FeatureDisabled",
                    "Plugins feature is not available for your edition."
                )
            );
        }

        var decryptedInstallationIdOrNull = idEncryption.TryDecrypt(request.InstallationId);
        if (decryptedInstallationIdOrNull is null || decryptedInstallationIdOrNull == Guid.Empty)
        {
            return Result.Failure<PluginGatewayForwardResult>(
                Error.Validation(ErrorCodes.InvalidId, "Invalid installation ID.")
            );
        }

        var decryptedInstallationId = decryptedInstallationIdOrNull.Value;
        var pluginRequest = new PluginApiRequest(
            InstallationId: decryptedInstallationId,
            TenantId: tenantId.Value,
            Path: request.Path ?? string.Empty,
            HttpMethod: request.HttpMethod,
            BodyJson: request.BodyJson,
            Headers: request.Headers is Dictionary<string, string> dict
                ? dict
                : new Dictionary<string, string>(request.Headers)
        );

        logger.LogDebug(
            "Forwarding {Method} /{Path} to plugin installation {InstallationId} for tenant {TenantId}",
            request.HttpMethod,
            request.Path,
            decryptedInstallationId,
            tenantId.Value
        );

        var response = await gateway.ForwardAsync(pluginRequest, ct);

        if (response.StatusCode == 429)
        {
            return Result.Success(
                new PluginGatewayForwardResult(
                    429,
                    null,
                    "RateLimitExceeded",
                    response.ErrorMessage ?? "Rate limit exceeded."
                )
            );
        }

        if (response.StatusCode == 403)
        {
            return Result.Failure<PluginGatewayForwardResult>(
                Error.Forbidden(
                    "Plugins.PermissionDenied",
                    response.ErrorMessage ?? "Plugin installation lacks required permission grants."
                )
            );
        }

        if (response.StatusCode == 404)
        {
            return Result.Failure<PluginGatewayForwardResult>(
                Error.NotFound("Plugins.NotFound", response.ErrorMessage ?? "Not found.")
            );
        }

        if (!response.IsSuccess)
        {
            return response.StatusCode switch
            {
                400 => Result.Success(
                    new PluginGatewayForwardResult(
                        400,
                        null,
                        "BadRequest",
                        response.ErrorMessage ?? "Bad request."
                    )
                ),
                502 => Result.Success(
                    new PluginGatewayForwardResult(
                        502,
                        null,
                        "BadGateway",
                        response.ErrorMessage ?? "Bad gateway."
                    )
                ),
                _ => Result.Success(
                    new PluginGatewayForwardResult(
                        response.StatusCode,
                        null,
                        "PluginError",
                        response.ErrorMessage ?? "Plugin error."
                    )
                ),
            };
        }

        return Result.Success(
            new PluginGatewayForwardResult(200, response.BodyJson ?? string.Empty, null, null)
        );
    }
}
