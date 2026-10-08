using Entitlements.Application.Queries.Editions.GetEditionPrices;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Editions.GetEditionPrices;

/// <summary>Get all prices for an edition.</summary>
/// <summary>
/// Represents the GetEditionPricesQuery type.
/// </summary>
public sealed record GetEditionPricesQuery(string EditionId) : IQuery<Result<EditionPriceListResponse>>;
