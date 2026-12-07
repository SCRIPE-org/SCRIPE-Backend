using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

/// <summary>
/// Exchanges a plugin API key for a short-lived signed plugin JWT after verifying API key
/// validity, active installation state, owning tenant match, and tenant operational health.
/// </summary>
public sealed class ExchangePluginTokenCommandHandler
    : IRequestHandler<ExchangePluginTokenCommand, Result<TokenExchangeResult>>
{
    private readonly IPluginApiKeyRepository _apiKeyRepository;
    private readonly IPluginTokenService _pluginTokenService;
    private readonly IPluginsUnitOfWork _unitOfWork;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IPluginInstallationRepository? _installationRepository;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="ExchangePluginTokenCommandHandler"/>.
    /// </summary>
    public ExchangePluginTokenCommandHandler(
        IPluginApiKeyRepository apiKeyRepository,
        IPluginTokenService pluginTokenService,
        IPluginsUnitOfWork unitOfWork,
        ITenantInfoResolver? tenantInfoResolver = null,
        IPluginInstallationRepository? installationRepository = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _apiKeyRepository = apiKeyRepository;
        _pluginTokenService = pluginTokenService;
        _unitOfWork = unitOfWork;
        _tenantInfoResolver = tenantInfoResolver;
        _installationRepository = installationRepository;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result<TokenExchangeResult>> Handle(
        ExchangePluginTokenCommand request,
        CancellationToken ct
    )
    {
        Guid installationId;
        Guid tenantId;
        Guid pluginDefinitionId;
        IReadOnlyList<string> grantedPermissions;

        using (
            var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ExchangePluginTokenCommandHandler.Handle"
            )
        )
        {
            var apiKey = await _apiKeyRepository.GetActiveByHashAsync(
                ComputeHash(request.ApiKey),
                request.InstallationId,
                ct
            );

            if (apiKey is null || !apiKey.IsActive || apiKey.IsDeleted)
                return Error.Unauthorized("Invalid or expired plugin API key.");

            if (apiKey.ExpiresAt.HasValue && apiKey.ExpiresAt < DateTime.UtcNow)
                return Error.Unauthorized("Plugin API key has expired.");

            var installation = apiKey.PluginInstallation
                ?? (
                    _installationRepository is not null
                        ? await _installationRepository.GetByIdAsync(
                            apiKey.PluginInstallationId,
                            ct
                        )
                        : null
                );

            if (
                installation is null
                || installation.IsDeleted
                || installation.Status != InstallationStatus.Active
                || installation.TenantId != apiKey.TenantId
            )
            {
                return Error.Unauthorized("Plugin installation is inactive or invalid.");
            }

            if (_tenantInfoResolver is not null)
            {
                var tenant = await _tenantInfoResolver.GetByIdAsync(apiKey.TenantId, ct);
                if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
                {
                    return Error.Unauthorized("Tenant is inactive or suspended.");
                }
            }

            grantedPermissions = PluginRuntimePermissions.GetActiveGrantedPermissions(
                installation,
                apiKey.TenantId
            );
            if (grantedPermissions.Count == 0 && _installationRepository is not null)
            {
                var hydrated = await _installationRepository.GetByIdAsync(
                    apiKey.PluginInstallationId,
                    ct
                );
                grantedPermissions = PluginRuntimePermissions.GetActiveGrantedPermissions(
                    hydrated,
                    apiKey.TenantId
                );
            }

            apiKey.LastUsedAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);

            installationId = apiKey.PluginInstallationId;
            tenantId = apiKey.TenantId;
            pluginDefinitionId = installation.PluginDefinitionId;
        }

        var accessToken = _pluginTokenService.GeneratePluginToken(
            installationId: installationId,
            tenantId: tenantId,
            pluginDefinitionId: pluginDefinitionId,
            permissions: grantedPermissions.Count > 0 ? grantedPermissions : null
        );

        return new TokenExchangeResult(
            AccessToken: accessToken,
            TenantId: tenantId,
            PluginInstallationId: installationId
        );
    }

    private static string ComputeHash(string input)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
