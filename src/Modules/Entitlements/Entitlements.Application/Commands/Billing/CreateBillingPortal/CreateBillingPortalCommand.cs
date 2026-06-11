using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Billing.CreateBillingPortal;

/// <summary>
/// Creates a Stripe Billing Portal session for a tenant.
/// Allows the tenant to manage payment methods, view invoices, and cancel.
/// </summary>
public sealed record CreateBillingPortalCommand(
    string TenantId,
    string ReturnUrl
) : ICommand<BillingPortalResponse>;
