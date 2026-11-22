using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.RevokePluginPermission;

/// <summary>
/// Handles revocation of a plugin permission grant.
/// Validates tenant ownership; idempotent if permission was never granted.
/// </summary>
public sealed class RevokePluginPermissionCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<RevokePluginPermissionCommand, Result>
{
    public async Task<Result> Handle(RevokePluginPermissionCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        var grant = installation.PermissionGrants.FirstOrDefault(g =>
            g.Permission == request.Permission
        );

        if (grant is null)
            return Result.Success();

        installation.PermissionGrants.Remove(grant);
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
