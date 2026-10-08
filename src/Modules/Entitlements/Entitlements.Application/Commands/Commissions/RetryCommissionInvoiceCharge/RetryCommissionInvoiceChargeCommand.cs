using AstraFlow.Mediator;

namespace Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;

/// <summary>Requests safe scheduling of a commission invoice charge retry.</summary>
/// <param name="InvoiceId">Encrypted commission invoice identifier from the API boundary.</param>
/// <summary>
/// Represents the RetryCommissionInvoiceChargeCommand type.
/// </summary>
public sealed record RetryCommissionInvoiceChargeCommand(string InvoiceId) : ICommand;
