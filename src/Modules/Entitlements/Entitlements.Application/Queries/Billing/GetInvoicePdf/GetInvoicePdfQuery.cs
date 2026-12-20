using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;

namespace Entitlements.Application.Queries.Billing.GetInvoicePdf;

/// <summary>
/// Generate a PDF for a specific invoice — server-side rendering.
/// Returns raw PDF bytes for download.
/// </summary>
public sealed record GetInvoicePdfQuery(string InvoiceId)
    : IQuery<Result<byte[]>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "invoices.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
