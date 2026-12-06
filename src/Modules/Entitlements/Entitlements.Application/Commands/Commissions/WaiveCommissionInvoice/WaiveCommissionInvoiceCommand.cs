using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Command payload record used to execute state changes for waive commission invoice command.
/// </summary>
/// <param name="InvoiceId">Encrypted commission invoice identifier from the API boundary.</param>
/// <param name="Reason">Required admin-supplied reason for waiving the invoice.</param>
/// <summary>
/// Represents the WaiveCommissionInvoiceCommand type.
/// </summary>
public sealed record WaiveCommissionInvoiceCommand(string InvoiceId, string Reason)
    : ICommand,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.waive";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
