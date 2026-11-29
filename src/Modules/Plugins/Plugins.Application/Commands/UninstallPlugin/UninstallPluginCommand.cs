using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>Command to soft-delete a plugin installation, transitioning it to Uninstalling status.</summary>
/// <summary>
/// Represents the UninstallPluginCommand type.
/// </summary>
public sealed record UninstallPluginCommand(Guid InstallationId, Guid TenantId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
