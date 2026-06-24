using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Command payload record used to execute state changes for waive commission invoice command.
/// Contains fields such as InvoiceId.
/// </summary>
public sealed record WaiveCommissionInvoiceCommand(string InvoiceId, string Reason) : ICommand;
