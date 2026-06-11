
using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Edition price record for API responses.</summary>
public sealed record EditionPriceResponse(
    string EditionId,
    string Currency,
    string BillingCycle,
    decimal Amount
);

/// <summary>All prices for a single edition.</summary>
public sealed record EditionPriceListResponse(
    string EditionId,
    string EditionName,
    List<EditionPriceResponse> Prices
);

/// <summary>Request to batch set prices for an edition.</summary>
public sealed record SetEditionPricesRequest(List<EditionPriceItem> Prices);

/// <summary>Single price item inside a batch set request.</summary>
public sealed record EditionPriceItem(Currency Currency, BillingCycle BillingCycle, decimal Amount);

/// <summary>Request to set or update an override cost adjustment.</summary>
public sealed record SetOverrideCostRequest(decimal AmountUsd, string? Reason);
