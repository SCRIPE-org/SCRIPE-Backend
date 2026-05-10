using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.GrantPluginPermission;

public class GrantPluginPermissionCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<GrantPluginPermissionCommand>
{
    public async Task<Result> Handle(GrantPluginPermissionCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        var alreadyGranted = installation.PermissionGrants
            .Any(g => g.Permission == request.Permission);

        if (alreadyGranted)
            return Result.Success();

        var grant = new PluginPermissionGrant
        {
            Id = Guid.NewGuid(),
            PluginInstallationId = request.InstallationId,
            TenantId = request.TenantId,
            Permission = request.Permission,
            GrantedByUserId = request.GrantedByUserId,
        };

        installation.PermissionGrants.Add(grant);
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
