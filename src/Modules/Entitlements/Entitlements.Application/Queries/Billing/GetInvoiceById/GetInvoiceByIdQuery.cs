using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetInvoiceById;

namespace Entitlements.Application.Queries.Billing.GetInvoiceById;

/// <summary>
/// Get a single invoice with all line items and payment transactions.
/// </summary>
public sealed record GetInvoiceByIdQuery(string Id)
    : IQuery<Result<InvoiceResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "invoices.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
