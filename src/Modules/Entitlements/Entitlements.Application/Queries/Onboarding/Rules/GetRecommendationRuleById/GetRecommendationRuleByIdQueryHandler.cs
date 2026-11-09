using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRuleById;

/// <summary>
/// Handler for retrieving the full details of a single RecommendationRule.
/// </summary>
public sealed class GetRecommendationRuleByIdQueryHandler
    : IRequestHandler<GetRecommendationRuleByIdQuery, Result<AdminRecommendationRuleResponse>>
{
    private readonly IRecommendationRuleRepository _rulesRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetRecommendationRuleByIdQueryHandler(
        IRecommendationRuleRepository rulesRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _rulesRepo = rulesRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<AdminRecommendationRuleResponse>> Handle(
        GetRecommendationRuleByIdQuery request,
        CancellationToken ct
    )
    {
        // 1. Decrypt ID
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("recommendation rule") }]
            );
        }
        var id = decryptedId.Value;

        // 2. Load entity
        var entity = await _rulesRepo.GetByIdAsync(id, ct);
        if (entity is null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("recommendation rule"));
        }

        // 3. Map to response DTO
        var response = new AdminRecommendationRuleResponse(
            Id: _idEncryption.Encrypt(entity.Id),
            Name: entity.Name,
            EditionCategoryId: entity.EditionCategoryId.HasValue
                ? _idEncryption.Encrypt(entity.EditionCategoryId.Value)
                : null,
            ConditionJson: entity.ConditionJson,
            RecommendedTierLevel: entity.RecommendedTierLevel,
            ScoreBonus: entity.ScoreBonus,
            ReasonEn: entity.ReasonEn,
            ReasonAr: entity.ReasonAr,
            Priority: entity.Priority,
            IsSystem: entity.IsSystem,
            IsActive: entity.IsActive,
            CreatedAt: entity.CreatedAt,
            ModifiedAt: entity.ModifiedAt
        );

        return response;
    }
}
