using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Events;
using Plugins.Application.Abstractions;
using Plugins.Domain.Events;

namespace Plugins.Application.Commands.DeactivatePlugin;

/// <summary>
/// Handles plugin deactivation. Validates tenant ownership and
/// transitions installation status to Disabled.
/// </summary>
public sealed class DeactivatePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<DeactivatePluginCommand, Result>
{
    public async Task<Result> Handle(DeactivatePluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        installation.Status = InstallationStatus.Disabled;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new PluginDeactivatedEvent(installation.Id, installation.TenantId),
            ct
        );

        return Result.Success();
    }
}
