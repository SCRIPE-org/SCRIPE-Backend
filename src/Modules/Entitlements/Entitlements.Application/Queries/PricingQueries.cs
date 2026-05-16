using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Queries;

/// <summary>Get all prices for an edition.</summary>
public sealed record GetEditionPricesQuery(string EditionId) : IRequest<Result<EditionPriceListResponse>>;

/// <summary>Preview price for an edition in a specific currency.</summary>
public sealed record PreviewPriceQuery(string EditionId, Currency Currency, SubscriptionType Type)
    : IRequest<Result<decimal>>;

/// <summary>Get exchange rates for a base currency.</summary>
public sealed record GetExchangeRatesQuery(Currency BaseCurrency)
    : IRequest<Result<Dictionary<string, decimal>>>;

/// <summary>Get full subscription analytics dashboard.</summary>
public sealed record GetSubscriptionDashboardQuery() : IRequest<Result<SubscriptionDashboardResponse>>;
