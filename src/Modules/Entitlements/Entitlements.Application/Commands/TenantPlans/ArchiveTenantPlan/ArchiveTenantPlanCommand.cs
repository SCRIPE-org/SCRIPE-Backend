using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

/// <summary>
/// Archive a tenant plan (Published → Archived).
/// No new subscriptions allowed, existing maintained.
/// </summary>
public sealed record ArchiveTenantPlanCommand(string Id, string TenantId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string WebhookEventType => "tenant_plan.archived";
}
