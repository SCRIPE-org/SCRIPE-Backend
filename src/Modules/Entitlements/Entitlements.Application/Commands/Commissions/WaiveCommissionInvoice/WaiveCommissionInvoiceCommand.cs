using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Command to waive commission invoice.
/// </summary>
public sealed record WaiveCommissionInvoiceCommand(string InvoiceId, string Reason) : ICommand;
