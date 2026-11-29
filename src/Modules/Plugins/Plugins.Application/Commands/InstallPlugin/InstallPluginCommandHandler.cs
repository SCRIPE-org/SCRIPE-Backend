using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Events;

namespace Plugins.Application.Commands.InstallPlugin;

/// <summary>
/// Handles plugin installation: validates plugin status (must be Published),
/// checks for duplicate installations, resolves the latest version, and creates
/// the installation record with Active status.
/// </summary>
public sealed class InstallPluginCommandHandler(
    IPluginDefinitionRepository pluginRepo,
    IPluginVersionRepository versionRepo,
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IDomainEventPublisher eventPublisher,
    IFeatureChecker featureChecker
) : IRequestHandler<InstallPluginCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(InstallPluginCommand request, CancellationToken ct)
    {
        var maxInstalled = await featureChecker.GetLimitAsync(
            request.TenantId,
            "Plugins.MaxInstalled",
            ct
        );
        if (maxInstalled >= 0)
        {
            var activeCount = await installationRepo.CountActiveByTenantAsync(request.TenantId, ct);
            if (activeCount >= maxInstalled)
            {
                return Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    $"Maximum installed plugins limit reached ({maxInstalled})."
                );
            }
        }

        var plugin = await pluginRepo.GetByIdAsync(request.PluginDefinitionId, ct);
        if (plugin is null)
            return Result.Failure<Guid>(Error.NotFound("Plugin not found"));

        if (plugin.Status != PluginStatus.Published)
            return Result.Failure<Guid>(
                Error.Validation("Plugin is not available for installation")
            );

        var existing = await installationRepo.GetByTenantAndPluginAsync(
            request.TenantId,
            request.PluginDefinitionId,
            ct
        );
        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Plugin is already installed"));

        var latestVersion = await versionRepo.GetLatestAsync(request.PluginDefinitionId, ct);
        if (latestVersion is null)
            return Result.Failure<Guid>(Error.Validation("No version available for this plugin"));

        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            PluginDefinitionId = request.PluginDefinitionId,
            TenantId = request.TenantId,
            PluginVersionId = latestVersion.Id,
            Status = InstallationStatus.Active,
            SettingsJson = request.SettingsJson,
            InstalledAt = DateTime.UtcNow,
            InstalledByUserId = request.InstalledByUserId,
            HealthCheckPassing = true,
        };

        await installationRepo.AddAsync(installation, ct);
        await uow.SaveChangesAsync(ct);

        // PluginInstallation is AuditableEntity (not AggregateRoot), so we publish directly.
        await eventPublisher.PublishAsync(
            new PluginInstalledEvent(
                installation.Id,
                installation.PluginDefinitionId,
                installation.TenantId
            ),
            ct
        );

        return Result.Success(installation.Id);
    }
}
