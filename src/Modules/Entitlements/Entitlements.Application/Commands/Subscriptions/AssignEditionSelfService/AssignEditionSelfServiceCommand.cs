using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>
/// Assign an edition to a self-service tenant during signup.
/// Same business logic as AssignEditionCommand but WITHOUT IRequireFeature,
/// since the tenant has no subscription yet (chicken-and-egg).
/// </summary>
public sealed record AssignEditionSelfServiceCommand(
    string TenantId,
    string EditionId,
    Currency Currency = Currency.USD,
    string? PromoCode = null
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.created";
}
