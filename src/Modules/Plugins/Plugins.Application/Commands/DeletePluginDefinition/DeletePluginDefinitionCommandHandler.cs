using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.DeletePluginDefinition;

/// <summary>
/// Handles plugin definition deletion.
///
/// Business Rules:
///   - Cannot delete a definition with active installations (prevents orphan installs).
///   - Uses the SCRIPE soft-delete convention: entities are never hard-deleted.
///   - The global query filter automatically excludes soft-deleted definitions from catalog queries.
/// </summary>
public sealed class DeletePluginDefinitionCommandHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<DeletePluginDefinitionCommand, Result<bool>>
{
    /// <summary>
    /// Guards against deleting definitions with active tenant installations,
    /// then soft-deletes the definition and persists changes.
    /// </summary>
    public async Task<Result<bool>> Handle(
        DeletePluginDefinitionCommand request,
        CancellationToken ct
    )
    {
        var definition = await pluginRepo.GetByIdAsync(request.Id, ct);
        if (definition is null)
            return Result.Failure<bool>(
                Error.NotFound($"Plugin definition {request.Id} not found")
            );

        // Guard: cannot delete a plugin that still has active tenant installations
        var activeInstalls = await installationRepo.GetActiveByStatusAsync(
            Plugins.Domain.Enums.InstallationStatus.Active,
            ct
        );

        if (activeInstalls.Any(i => i.PluginDefinitionId == request.Id))
            return Result.Failure<bool>(
                Error.Validation(
                    "Cannot delete a plugin definition that has active tenant installations."
                )
            );

        // Soft-delete — the AuditableEntity base sets IsDeleted, DeletedAt, DeletedBy
        pluginRepo.Delete(definition);
        await uow.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
