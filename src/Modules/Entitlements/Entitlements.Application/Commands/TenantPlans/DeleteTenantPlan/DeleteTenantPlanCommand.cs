using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantPlans.DeleteTenantPlan;

/// <summary>
/// Soft-delete a tenant plan.
/// Blocked if there are active subscribers — callers must migrate users first.
/// </summary>
public sealed record DeleteTenantPlanCommand(string Id, string TenantId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string WebhookEventType => "tenant_plan.deleted";
}
