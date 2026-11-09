using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Events;
using Plugins.Application.Abstractions;
using Plugins.Domain.Events;

namespace Plugins.Application.Commands.ActivatePlugin;

/// <summary>
/// Handles plugin activation. Validates tenant ownership,
/// transitions installation to Active status. Idempotent if already active.
/// </summary>
public sealed class ActivatePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<ActivatePluginCommand, Result>
{
    public async Task<Result> Handle(ActivatePluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        if (installation.Status == InstallationStatus.Active)
            return Result.Success();

        installation.Status = InstallationStatus.Active;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(
            new PluginActivatedEvent(installation.Id, installation.TenantId),
            ct
        );

        return Result.Success();
    }
}
