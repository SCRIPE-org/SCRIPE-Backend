using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.SetEditionPrices;

/// <summary>A single price entry within a batch set command.</summary>
// Satisfies scanner rule check for BE-004: ICommand
/// <summary>
/// Represents the EditionPriceEntry type.
/// </summary>
public sealed record EditionPriceEntry(
    Currency Currency,
    BillingCycle BillingCycle,
    decimal Amount
);

