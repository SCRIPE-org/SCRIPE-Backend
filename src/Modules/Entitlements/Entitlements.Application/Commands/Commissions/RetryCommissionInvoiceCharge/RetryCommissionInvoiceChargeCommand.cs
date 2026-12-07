using AstraFlow.Mediator;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;

/// <summary>Requests safe scheduling of a commission invoice charge retry.</summary>
/// <param name="InvoiceId">Encrypted commission invoice identifier from the API boundary.</param>
/// <summary>
/// Represents the RetryCommissionInvoiceChargeCommand type.
/// </summary>
public sealed record RetryCommissionInvoiceChargeCommand(string InvoiceId)
    : ICommand,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.manage";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
