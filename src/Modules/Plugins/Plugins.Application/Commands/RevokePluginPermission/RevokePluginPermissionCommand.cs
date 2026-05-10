using Core.Application.Cqrs;

namespace Plugins.Application.Commands.RevokePluginPermission;

public record RevokePluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    string Permission
) : ICommand;
