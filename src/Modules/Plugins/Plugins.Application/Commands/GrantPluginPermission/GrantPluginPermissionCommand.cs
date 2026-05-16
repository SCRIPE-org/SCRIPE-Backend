using AstraFlow.Mediator;

namespace Plugins.Application.Commands.GrantPluginPermission;

public record GrantPluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid GrantedByUserId,
    string Permission
) : IRequest<Result>;
