using Entitlements.Application.Queries.Pricing.PreviewPrice;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.PreviewPrice;

/// <summary>Preview price for an edition in a specific currency.</summary>
/// <summary>
/// Represents the PreviewPriceQuery type.
/// </summary>
public sealed record PreviewPriceQuery(string EditionId, Currency Currency, SubscriptionType Type)
    : IQuery<Result<decimal>>;
