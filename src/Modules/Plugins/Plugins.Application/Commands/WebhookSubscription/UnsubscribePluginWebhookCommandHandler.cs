using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Handles webhook unsubscription. Validates tenant AND installation ownership and
/// permanently deletes the subscription record.
/// </summary>
public sealed class UnsubscribePluginWebhookCommandHandler(
    IPluginWebhookSubscriptionRepository subscriptionRepo,
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UnsubscribePluginWebhookCommand, Result>
{
    public async Task<Result> Handle(UnsubscribePluginWebhookCommand request, CancellationToken ct)
    {
        var subscription = await subscriptionRepo.GetByIdAsync(request.SubscriptionId, ct);

        // Collapse "doesn't exist", "belongs to another tenant", and "belongs to another
        // installation within the same tenant" into the identical NotFound response --
        // matching every other handler in this module (see GetPluginDataStoreQueryHandler,
        // SetPluginDataCommandHandler, etc.). Previously this was the one handler in the
        // module that distinguished missing-vs-wrong-tenant via a different error code
        // (Forbidden vs NotFound), creating a narrow existence oracle.
        if (
            subscription is null
            || subscription.TenantId != request.TenantId
            || subscription.PluginInstallationId != request.CallerInstallationId
        )
            return Result.Failure(Error.NotFound("Subscription not found"));

        var installation = await installationRepo.GetByIdAsync(
            subscription.PluginInstallationId,
            ct
        );
        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != request.TenantId
        )
            return Result.Failure(Error.NotFound("Subscription not found"));

        if (installation.Status != InstallationStatus.Active)
            return Result.Failure(
                Error.Forbidden(
                    "Plugins.InstallationInactive",
                    "Plugin installation is not active."
                )
            );

        if (
            !PluginRuntimePermissions.HasGrant(
                installation,
                request.TenantId,
                PluginRuntimePermissions.WebhooksSubscribe
            )
        )
            return Result.Failure(
                Error.Forbidden(
                    "Plugins.PermissionDenied",
                    $"Plugin installation lacks required permission '{PluginRuntimePermissions.WebhooksSubscribe}'."
                )
            );

        subscriptionRepo.Delete(subscription);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
