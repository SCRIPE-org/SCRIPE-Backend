using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Handles webhook unsubscription. Validates tenant ownership and
/// permanently deletes the subscription record.
/// </summary>
public sealed class UnsubscribePluginWebhookCommandHandler(
    IPluginWebhookSubscriptionRepository subscriptionRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UnsubscribePluginWebhookCommand, Result>
{
    public async Task<Result> Handle(UnsubscribePluginWebhookCommand request, CancellationToken ct)
    {
        var subscription = await subscriptionRepo.GetByIdAsync(request.SubscriptionId, ct);
        if (subscription is null)
            return Result.Failure(Error.NotFound("Subscription not found"));

        if (subscription.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        subscriptionRepo.Delete(subscription);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
