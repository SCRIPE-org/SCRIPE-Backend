using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Subscriptions.ConvertTrial;

/// <summary>Convert a trial subscription into a real (paid) plan.</summary>
/// <summary>
/// Represents the ConvertTrialCommand type.
/// </summary>
public sealed record ConvertTrialCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.trial_converted";
}
