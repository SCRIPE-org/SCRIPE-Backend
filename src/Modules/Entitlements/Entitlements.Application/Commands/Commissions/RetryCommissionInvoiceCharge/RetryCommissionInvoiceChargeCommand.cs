using Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge;

public record RetryCommissionInvoiceChargeCommand(string InvoiceId) : ICommand;
