using AstraFlow.Mediator;
using Core.Application.Common;
using System;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Query to fetch get last exchange rates update information.
/// </summary>
public sealed record GetLastExchangeRatesUpdateQuery : IQuery<Result<DateTime?>>;
