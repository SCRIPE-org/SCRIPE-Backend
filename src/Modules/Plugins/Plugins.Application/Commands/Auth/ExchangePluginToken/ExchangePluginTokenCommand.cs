using AstraFlow.Mediator;
using Core.Application.Common;
using System;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

/// <summary>
/// Command to exchange plugin token.
/// </summary>
public sealed record ExchangePluginTokenCommand(
    string ApiKey,
    Guid InstallationId
) : ICommand<TokenExchangeResult>;

/// <summary>
/// Data transfer object representing a token exchange result.
/// </summary>
public sealed record TokenExchangeResult(
    string AccessToken,
    Guid TenantId,
    Guid PluginInstallationId
);
