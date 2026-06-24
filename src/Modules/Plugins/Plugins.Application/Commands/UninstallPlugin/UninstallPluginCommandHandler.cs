using Core.Application.Common;
using Core.Application.Events;
using Plugins.Application.Abstractions;
using Plugins.Domain.Events;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>
/// Handles plugin uninstallation. Validates tenant ownership,
/// transitions status to Uninstalling, and soft-deletes the installation record.
/// Raises <see cref="PluginUninstalledEvent"/> for cleanup handlers and webhook dispatch.
/// </summary>
public sealed class UninstallPluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IDomainEventPublisher eventPublisher
) : IRequestHandler<UninstallPluginCommand, Result>
{
    public async Task<Result> Handle(UninstallPluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        var pluginDefinitionId = installation.PluginDefinitionId;
        var tenantId = installation.TenantId;

        installation.Status = InstallationStatus.Uninstalling;
        installationRepo.Delete(installation);
        await uow.SaveChangesAsync(ct);

        // PluginInstallation is AuditableEntity (not AggregateRoot), so we publish directly.
        await eventPublisher.PublishAsync(new PluginUninstalledEvent(
            installation.Id,
            pluginDefinitionId,
            tenantId), ct);

        return Result.Success();
    }
}
