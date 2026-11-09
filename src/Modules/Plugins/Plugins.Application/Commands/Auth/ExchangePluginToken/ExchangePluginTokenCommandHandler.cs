using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

/// <summary>
/// Executes the business operations for processing the <see cref="ExchangePluginToken"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ExchangePluginTokenCommandHandler
    : IRequestHandler<ExchangePluginTokenCommand, Result<TokenExchangeResult>>
{
    private readonly IPluginApiKeyRepository _apiKeyRepository;
    private readonly IPluginTokenService _pluginTokenService;
    private readonly IPluginsUnitOfWork _unitOfWork;

    public ExchangePluginTokenCommandHandler(
        IPluginApiKeyRepository apiKeyRepository,
        IPluginTokenService pluginTokenService,
        IPluginsUnitOfWork unitOfWork
    )
    {
        _apiKeyRepository = apiKeyRepository;
        _pluginTokenService = pluginTokenService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<TokenExchangeResult>> Handle(
        ExchangePluginTokenCommand request,
        CancellationToken ct
    )
    {
        var apiKey = await _apiKeyRepository.GetActiveByHashAsync(
            ComputeHash(request.ApiKey),
            request.InstallationId,
            ct
        );

        if (apiKey is null || !apiKey.IsActive)
            return Error.Unauthorized("Invalid or expired plugin API key.");

        if (apiKey.ExpiresAt.HasValue && apiKey.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized("Plugin API key has expired.");

        // Update last-used timestamp and persist the change
        apiKey.LastUsedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        // Generate a real signed JWT with plugin-scoped claims.
        var pluginDefinitionId = apiKey.PluginInstallation?.PluginDefinitionId ?? Guid.Empty;

        var accessToken = _pluginTokenService.GeneratePluginToken(
            installationId: apiKey.PluginInstallationId,
            tenantId: apiKey.TenantId,
            pluginDefinitionId: pluginDefinitionId
        );

        return new TokenExchangeResult(
            AccessToken: accessToken,
            TenantId: apiKey.TenantId,
            PluginInstallationId: apiKey.PluginInstallationId
        );
    }

    private static string ComputeHash(string input)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
