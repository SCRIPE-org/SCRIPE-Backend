using Entitlements.Application.Queries.Promotions.GetEditionPromotions;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Promotions.GetEditionPromotions;

/// <summary>Get all promotions for an edition.</summary>
/// <summary>
/// Represents the GetEditionPromotionsQuery type.
/// </summary>
public sealed record GetEditionPromotionsQuery(string EditionId)
    : IQuery<Result<List<EditionPromotionResponse>>>;
