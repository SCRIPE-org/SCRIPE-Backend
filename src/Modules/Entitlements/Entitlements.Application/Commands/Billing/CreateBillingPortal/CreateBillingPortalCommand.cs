using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing.CreateBillingPortal;

/// <summary>
/// Creates a Stripe Billing Portal session for a tenant.
/// Allows the tenant to manage payment methods, view invoices, and cancel.
/// </summary>
public sealed record CreateBillingPortalCommand(string TenantId, string ReturnUrl)
    : ICommand<BillingPortalResponse>,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "billing.manage";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
