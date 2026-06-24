using AstraFlow.Mediator;
using Core.Application.Common;
using System;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Query criteria record used to fetch records for get last exchange rates update query.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
public sealed record GetLastExchangeRatesUpdateQuery : IQuery<Result<DateTime?>>;
