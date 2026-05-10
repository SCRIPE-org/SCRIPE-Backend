using Core.Application.Cqrs;

namespace Plugins.Application.Commands.GrantPluginPermission;

public record GrantPluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid GrantedByUserId,
    string Permission
) : ICommand;
