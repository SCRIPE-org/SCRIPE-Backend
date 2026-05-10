using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

public class UnsubscribePluginWebhookCommandHandler(
    IPluginWebhookSubscriptionRepository subscriptionRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<UnsubscribePluginWebhookCommand>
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
