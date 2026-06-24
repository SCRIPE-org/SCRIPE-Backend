using AstraFlow.Mediator;
using Core.Application.Common;
using System;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

public sealed record GetLastExchangeRatesUpdateQuery : IQuery<Result<DateTime?>>;
