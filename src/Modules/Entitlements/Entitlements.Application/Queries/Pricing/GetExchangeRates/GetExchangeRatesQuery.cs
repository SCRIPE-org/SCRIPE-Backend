using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Pricing.GetExchangeRates;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>Get exchange rates for a base currency.</summary>
/// <summary>
/// Represents the GetExchangeRatesQuery type.
/// </summary>
public sealed record GetExchangeRatesQuery(Currency BaseCurrency)
    : IQuery<Result<Dictionary<string, decimal>>>;
