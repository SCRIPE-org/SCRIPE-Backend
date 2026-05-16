using AstraFlow.Mediator;

namespace Plugins.Application.Commands.RevokePluginPermission;

public record RevokePluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    string Permission
) : IRequest<Result>;
