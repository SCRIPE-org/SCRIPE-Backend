using Core.Application.Common;

namespace Plugins.Application.Commands.GrantPluginPermission;

/// <summary>Command to grant a specific platform permission to a plugin installation on behalf of a tenant admin.</summary>
/// <summary>
/// Represents the GrantPluginPermissionCommand type.
/// </summary>
public sealed record GrantPluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid GrantedByUserId,
    string Permission
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
