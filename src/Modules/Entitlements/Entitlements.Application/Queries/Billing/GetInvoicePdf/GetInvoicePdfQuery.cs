using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetInvoicePdf;

/// <summary>
/// Generate a PDF for a specific invoice — server-side rendering.
/// Returns raw PDF bytes for download.
/// </summary>
public sealed record GetInvoicePdfQuery(string InvoiceId) : IQuery<Result<byte[]>>;
