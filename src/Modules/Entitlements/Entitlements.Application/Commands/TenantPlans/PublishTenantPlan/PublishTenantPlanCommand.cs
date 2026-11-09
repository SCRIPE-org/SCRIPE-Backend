using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantPlans.PublishTenantPlan;

/// <summary>
/// Publish a tenant plan (Draft → Published).
/// Creates a new TenantPlanVersion snapshot.
/// </summary>
public sealed record PublishTenantPlanCommand(string Id, string TenantId, string? ChangeNotes)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlans:", "TenantPlanVersions:"];
    public string WebhookEventType => "tenant_plan.published";
}
