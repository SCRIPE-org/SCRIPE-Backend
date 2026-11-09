using System;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

/// <summary>
/// Command payload record used to execute state changes for exchange plugin token command.
/// Contains fields such as ApiKey, InstallationId, AccessToken, TenantId.
/// </summary>
public sealed record ExchangePluginTokenCommand(string ApiKey, Guid InstallationId)
    : ICommand<TokenExchangeResult>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}

/// <summary>
/// Defines utility methods and parameters for the Token Exchange Result component within the identity, billing, or system layers.
/// </summary>
public sealed record TokenExchangeResult(
    string AccessToken,
    Guid TenantId,
    Guid PluginInstallationId
);
