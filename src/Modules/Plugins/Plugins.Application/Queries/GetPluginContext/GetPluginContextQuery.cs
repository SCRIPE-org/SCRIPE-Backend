using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Queries.GetPluginContext;

/// <summary>Specifies which plugin context payload to resolve.</summary>
public enum PluginContextKind
{
    Tenant = 0,
    User = 1,
    Features = 2,
}

/// <summary>Resolves validated runtime context (tenant, user, or features) for an active Tier 2 plugin token.</summary>
public sealed record GetPluginContextQuery(PluginContextKind Kind)
    : IQuery<Result<object>>;

/// <summary>Handles <see cref="GetPluginContextQuery"/> with plugin-token, entitlement, and installation grant enforcement.</summary>
public sealed class GetPluginContextQueryHandler(
    ICurrentUser currentUser,
    IFeatureChecker featureChecker,
    IPluginInstallationRepository installationRepo
) : IRequestHandler<GetPluginContextQuery, Result<object>>
{
    /// <inheritdoc />
    public async Task<Result<object>> Handle(
        GetPluginContextQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId =
            currentUser.ContextTenantId
            ?? currentUser.EffectiveTenantId
            ?? currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return Result.Failure<object>(
                Error.Unauthorized(
                    "Plugins.TenantContextRequired",
                    "A valid tenant context is required for plugin context requests."
                )
            );
        }

        if (!await featureChecker.IsEnabledAsync(tenantId.Value, "Plugins.Enabled", ct))
        {
            return Result.Failure<object>(
                Error.Forbidden(
                    "Plugins.FeatureDisabled",
                    "Plugins feature is not enabled for this tenant."
                )
            );
        }

        if (!PluginRuntimePermissions.IsPluginTokenPrincipal(currentUser))
        {
            return Result.Failure<object>(
                Error.Forbidden(
                    "Plugins.TokenRequired",
                    "A valid plugin-scoped access token is required."
                )
            );
        }

        var installationId = PluginRuntimePermissions.ResolvePluginInstallationId(currentUser);
        if (installationId is null)
        {
            return Result.Failure<object>(
                Error.Forbidden(
                    "Plugins.InstallationInvalid",
                    "Plugin installation identity could not be verified."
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
            return Result.Failure<object>(
                Error.Forbidden(
                    "Plugins.InstallationInactive",
                    "Plugin installation is inactive or invalid."
                )
            );
        }

        if (
            !PluginRuntimePermissions.HasGrant(
                installation,
                tenantId.Value,
                PluginRuntimePermissions.ContextRead
            )
        )
        {
            return Result.Failure<object>(
                Error.Forbidden(
                    "Plugins.PermissionDenied",
                    $"Plugin installation lacks required permission '{PluginRuntimePermissions.ContextRead}'."
                )
            );
        }

        switch (request.Kind)
        {
            case PluginContextKind.Tenant:
                return Result.Success<object>(new { tenantId });

            case PluginContextKind.User:
                if (currentUser.Id is null || currentUser.Id == Guid.Empty)
                {
                    return Result.Failure<object>(
                        Error.Unauthorized(
                            "Plugins.UserContextRequired",
                            "Authenticated user required."
                        )
                    );
                }

                return Result.Success<object>(
                    new
                    {
                        userId = currentUser.Id,
                        username = currentUser.Username,
                        tenantId,
                    }
                );

            case PluginContextKind.Features:
                return Result.Success<object>(new { features = Array.Empty<string>() });

            default:
                return Result.Failure<object>(
                    Error.Validation(ErrorCodes.InvalidFormat, "Unsupported plugin context kind.")
                );
        }
    }
}
