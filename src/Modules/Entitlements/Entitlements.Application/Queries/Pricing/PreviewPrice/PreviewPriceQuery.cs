using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Pricing.PreviewPrice;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Pricing.PreviewPrice;

/// <summary>Preview price for an edition in a specific currency.</summary>
/// <summary>
/// Represents the PreviewPriceQuery type.
/// </summary>
public sealed record PreviewPriceQuery(string EditionId, Currency Currency, SubscriptionType Type)
    : IQuery<Result<decimal>>;
