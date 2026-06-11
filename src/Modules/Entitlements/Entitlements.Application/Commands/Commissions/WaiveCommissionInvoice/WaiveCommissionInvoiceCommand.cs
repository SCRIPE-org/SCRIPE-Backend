using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

public record WaiveCommissionInvoiceCommand(string InvoiceId, string Reason) : ICommand;
