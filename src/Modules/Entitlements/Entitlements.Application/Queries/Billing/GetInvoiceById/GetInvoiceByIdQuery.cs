using Entitlements.Application.Queries.Billing.GetInvoiceById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetInvoiceById;

/// <summary>
/// Get a single invoice with all line items and payment transactions.
/// </summary>
public sealed record GetInvoiceByIdQuery(string Id)
    : IQuery<Result<InvoiceResponse>>;
