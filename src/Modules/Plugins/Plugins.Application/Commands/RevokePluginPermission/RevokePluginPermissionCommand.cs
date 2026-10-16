using Core.Application.Common;

namespace Plugins.Application.Commands.RevokePluginPermission;

/// <summary>Command to revoke a previously granted permission from a plugin installation.</summary>
/// <summary>
/// Represents the RevokePluginPermissionCommand type.
/// </summary>
public sealed record RevokePluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    string Permission
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
