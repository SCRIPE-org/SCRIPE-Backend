using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;

/// <summary>
/// Publish a tenant plan (Draft → Published).
/// Creates a new TenantPlanVersion snapshot.
/// </summary>
public sealed record PublishTenantPlanCommand(
    string Id,
    string TenantId,
    string? ChangeNotes
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["TenantPlans:", "TenantPlanVersions:"];
    public string WebhookEventType => "tenant_plan.published";
}
