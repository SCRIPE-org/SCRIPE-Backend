using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Events;
using Plugins.Application.Abstractions;
using Plugins.Domain.Events;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Handles rollback of a plugin installation to a previously active version.
///
/// Business Rules:
///   - Validates tenant ownership before any mutation.
///   - Verifies the target version belongs to the same plugin definition.
///   - Reverts <see cref="PluginInstallation.PluginVersionId"/> to the requested previous version.
///   - Raises <see cref="PluginVersionUpgradedEvent"/> with inverted old/new semantics to record the rollback.
///
/// Safety: Rollback does NOT deactivate the plugin — it simply changes the pinned version,
/// allowing the next API call to use the previous version's manifest and endpoint configuration.
/// </summary>
public sealed class RollbackPluginInstallationCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginVersionRepository versionRepo,
    IPluginsUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<RollbackPluginInstallationCommand, Result>
{
    public async Task<Result> Handle(
        RollbackPluginInstallationCommand request,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Plugin installation not found."));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied."));

        var previousVersion = await versionRepo.GetByIdAsync(request.PreviousVersionId, ct);
        if (
            previousVersion is null
            || previousVersion.PluginDefinitionId != installation.PluginDefinitionId
        )
            return Result.Failure(
                Error.Validation("The specified version does not belong to this plugin.")
            );

        if (installation.PluginVersionId == request.PreviousVersionId)
            return Result.Failure(Error.Validation("Plugin is already on the specified version."));

        var rolledBackFromVersion = installation.PluginVersionId;

        installation.PluginVersionId = request.PreviousVersionId;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        // Reuse PluginVersionUpgradedEvent — the "upgrade" is a rollback in this context.
        // old = the version we just left, new = the version we rolled back to.
        await eventPublisher.PublishAsync(
            new PluginVersionUpgradedEvent(
                installation.Id,
                installation.TenantId,
                OldVersionId: rolledBackFromVersion,
                NewVersionId: request.PreviousVersionId
            ),
            ct
        );

        return Result.Success();
    }
}
