using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.DeactivatePlugin;

/// <summary>Command to temporarily disable a plugin installation without uninstalling it.</summary>
/// <summary>
/// Represents the DeactivatePluginCommand type.
/// </summary>
public sealed record DeactivatePluginCommand(Guid InstallationId, Guid TenantId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
