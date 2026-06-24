using AstraFlow.Mediator;
using Core.Application.Common;
using System;

namespace Plugins.Application.Commands.Auth.ExchangePluginToken;

public sealed record ExchangePluginTokenCommand(
    string ApiKey,
    Guid InstallationId
) : ICommand<TokenExchangeResult>;

public sealed record TokenExchangeResult(
    string AccessToken,
    Guid TenantId,
    Guid PluginInstallationId
);
