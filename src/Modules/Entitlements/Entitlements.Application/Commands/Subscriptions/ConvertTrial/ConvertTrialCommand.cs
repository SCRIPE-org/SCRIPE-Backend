using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Domain.Entities;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Subscriptions.ConvertTrial;

/// <summary>Convert a trial subscription into a real (paid) plan.</summary>
/// <summary>
/// Represents the ConvertTrialCommand type.
/// </summary>
public sealed record ConvertTrialCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.trial_converted";
}
