using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>Get all promotions for an edition.</summary>
public sealed record GetEditionPromotionsQuery(string EditionId)
    : IQuery<List<EditionPromotionResponse>>;

/// <summary>Response DTO for edition promotions.</summary>
public sealed record EditionPromotionResponse(
    string Id,
    string EditionId,
    string Name,
    string? Description,
    string Type,
    decimal DiscountValue,
    string? DiscountCurrency,
    int DurationDays,
    string? ApplicableCycle,
    bool RequiresCode,
    string? PromoCode,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int? MaxRedemptions,
    int CurrentRedemptions,
    bool FirstTimeOnly,
    bool IsActive,
    DateTime CreatedAt
);

/// <summary>Handler for GetEditionPromotionsQuery.</summary>
public sealed class GetEditionPromotionsQueryHandler
    : IQueryHandler<GetEditionPromotionsQuery, List<EditionPromotionResponse>>
{
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionPromotionsQueryHandler(
        IEditionPromotionRepository promoRepo,
        IIdEncryptionService idEncryption
    )
    {
        _promoRepo = promoRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<EditionPromotionResponse>>> Handle(
        GetEditionPromotionsQuery request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound("INVALID_ID", "Invalid edition ID.");

        var promotions = await _promoRepo.GetByEditionAsync(editionId, ct);

        var response = promotions
            .Select(p => new EditionPromotionResponse(
                Id: _idEncryption.Encrypt(p.Id),
                EditionId: _idEncryption.Encrypt(p.EditionId),
                Name: p.Name,
                Description: p.Description,
                Type: p.Type.ToString(),
                DiscountValue: p.DiscountValue,
                DiscountCurrency: p.DiscountCurrency?.ToString(),
                DurationDays: p.DurationDays,
                ApplicableCycle: p.ApplicableCycle?.ToString(),
                RequiresCode: p.RequiresCode,
                PromoCode: p.RequiresCode ? p.PromoCode : null,
                ValidFrom: p.ValidFrom,
                ValidUntil: p.ValidUntil,
                MaxRedemptions: p.MaxRedemptions,
                CurrentRedemptions: p.CurrentRedemptions,
                FirstTimeOnly: p.FirstTimeOnly,
                IsActive: p.IsActive,
                CreatedAt: p.CreatedAt
            ))
            .ToList();

        return response;
    }
}
