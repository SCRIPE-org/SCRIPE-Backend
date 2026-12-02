using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Editions.GetEditionPrices;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Editions.GetEditionPrices;

/// <summary>Get all prices for an edition.</summary>
/// <summary>
/// Represents the GetEditionPricesQuery type.
/// </summary>
public sealed record GetEditionPricesQuery(string EditionId)
    : IQuery<Result<EditionPriceListResponse>>;
