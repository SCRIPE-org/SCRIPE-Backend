using Core.Application.DTOs;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Maps webhook HTTP request DTOs onto AstraFlow commands cleanly.
/// </summary>
public static class WebhookCommandMapper
{
    public static CreateWebhookSubscriptionCommand ToCreateCommand(CreateWebhookRequest request) =>
        new(
            request.Url,
            request.Description,
            request.Events,
            request.Scope,
            request.MaxRetries,
            request.MaxConsecutiveFailures,
            request.Name,
            request.Environment,
            request.UseCase,
            request.IconKey,
            request.IconColor,
            request.OwnerUserId,
            request.TimeoutSeconds,
            request.RetryBackoffStrategy,
            request.InitialRetryDelaySeconds,
            request.MaxRetryDelaySeconds,
            request.DeadLetterEnabled,
            request.SubscribeAllEvents,
            request.Tags,
            request.AlertingEnabled,
            request.AlertFailureRatePercent,
            request.AlertWindowMinutes
        );

    public static UpdateWebhookSubscriptionCommand ToUpdateCommand(
        string id,
        UpdateWebhookRequest request
    ) =>
        new(
            id,
            request.Url,
            request.Description,
            request.Events,
            request.Scope,
            request.MaxRetries,
            request.MaxConsecutiveFailures,
            request.Name,
            request.UseCase,
            request.IconKey,
            request.IconColor,
            request.OwnerUserId,
            request.TimeoutSeconds,
            request.RetryBackoffStrategy,
            request.InitialRetryDelaySeconds,
            request.MaxRetryDelaySeconds,
            request.DeadLetterEnabled,
            request.SubscribeAllEvents,
            request.Tags,
            request.AlertingEnabled,
            request.AlertFailureRatePercent,
            request.AlertWindowMinutes
        );
}
