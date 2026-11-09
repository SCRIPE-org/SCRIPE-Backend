using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>Command to re-activate a disabled plugin installation.
/// Requires the Plugins.MaxInstalled feature to validate tenant quota.
/// </summary>
public sealed record ActivatePluginCommand(Guid InstallationId, Guid TenantId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
