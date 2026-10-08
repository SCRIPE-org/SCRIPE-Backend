using Entitlements.Application.Queries.Promotions.GetEditionPromotions;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Promotions.GetEditionPromotions;

/// <summary>Handler for GetEditionPromotionsQuery.</summary>
/// <summary>
/// Represents the GetEditionPromotionsQueryHandler type.
/// </summary>
public sealed class GetEditionPromotionsQueryHandler
    : IRequestHandler<GetEditionPromotionsQuery, Result<List<EditionPromotionResponse>>>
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
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound("INVALID_ID", "Invalid edition ID.");
        var editionId = decryptedEditionId.Value;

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
