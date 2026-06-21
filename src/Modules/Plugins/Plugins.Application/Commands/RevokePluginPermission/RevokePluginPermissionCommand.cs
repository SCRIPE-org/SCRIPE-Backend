using AstraFlow.Mediator;

namespace Plugins.Application.Commands.RevokePluginPermission;

/// <summary>Command to revoke a previously granted permission from a plugin installation.</summary>
public sealed record RevokePluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    string Permission
) : ICommand;
