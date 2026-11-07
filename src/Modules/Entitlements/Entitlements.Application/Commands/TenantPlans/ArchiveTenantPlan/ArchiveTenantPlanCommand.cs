using Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.TenantPlans.ArchiveTenantPlan;

/// <summary>
/// Archive a tenant plan (Published → Archived).
/// No new subscriptions allowed, existing maintained.
/// </summary>
public sealed record ArchiveTenantPlanCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string WebhookEventType => "tenant_plan.archived";
}
