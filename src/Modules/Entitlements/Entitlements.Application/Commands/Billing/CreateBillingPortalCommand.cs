using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Creates a Stripe Billing Portal session for a tenant.
/// Allows the tenant to manage payment methods, view invoices, and cancel.
/// </summary>
public sealed record CreateBillingPortalCommand(
    string TenantId,
    string ReturnUrl
) : ICommand<BillingPortalResponse>;
