using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.RevokePluginPermission;

/// <summary>Command to revoke a previously granted permission from a plugin installation.</summary>
/// <summary>
/// Represents the RevokePluginPermissionCommand type.
/// </summary>
public sealed record RevokePluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    string Permission
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
