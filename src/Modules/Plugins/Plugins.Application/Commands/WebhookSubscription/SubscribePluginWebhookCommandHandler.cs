using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Handles webhook subscription creation. Validates tenant ownership,
/// requires Active installation status, and creates the subscription record.
/// </summary>
public sealed class SubscribePluginWebhookCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginWebhookSubscriptionRepository subscriptionRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<SubscribePluginWebhookCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        SubscribePluginWebhookCommand request,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != request.TenantId
            || installation.Id != request.CallerInstallationId
        )
            return Result.Failure<Guid>(Error.NotFound("Installation not found"));

        if (installation.Status != InstallationStatus.Active)
            return Result.Failure<Guid>(
                Error.Validation("Plugin must be active to subscribe to events")
            );

        if (
            !PluginRuntimePermissions.HasGrant(
                installation,
                request.TenantId,
                PluginRuntimePermissions.WebhooksSubscribe
            )
        )
            return Result.Failure<Guid>(
                Error.Forbidden(
                    "Plugins.PermissionDenied",
                    $"Plugin installation lacks required permission '{PluginRuntimePermissions.WebhooksSubscribe}'."
                )
            );

        if (!WebhookUrlPolicy.IsStructurallyValid(request.CallbackUrl))
            return Result.Failure<Guid>(
                Error.Validation(
                    "Webhook.InvalidUrl",
                    "Webhook callback URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
                )
            );

        var subscription = new PluginWebhookSubscription
        {
            Id = Guid.NewGuid(),
            PluginInstallationId = request.InstallationId,
            TenantId = request.TenantId,
            EventType = request.EventType,
            CallbackUrl = request.CallbackUrl.Trim(),
            IsActive = true,
        };

        await subscriptionRepo.AddAsync(subscription, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success(subscription.Id);
    }
}
