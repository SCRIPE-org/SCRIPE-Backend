using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;

/// <summary>
/// Handler for updating an existing RecommendationRule.
/// </summary>
public sealed class UpdateRecommendationRuleCommandHandler
    : IRequestHandler<UpdateRecommendationRuleCommand, Result>
{
    private readonly IRecommendationRuleRepository _rulesRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateRecommendationRuleCommandHandler(
        IRecommendationRuleRepository rulesRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _rulesRepo = rulesRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateRecommendationRuleCommand request, CancellationToken ct)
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

        // 3. System-name protection
        if (
            entity.IsSystem
            && !string.Equals(request.Name, entity.Name, StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation("SystemName", "Cannot change the name of a system rule.");
        }

        // 4. Uniqueness check on Name
        if (await _rulesRepo.NameExistsAsync(request.Name, id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("recommendation rule")
            );
        }

        // 5. Validate ConditionJson
        try
        {
            JsonDocument.Parse(request.ConditionJson);
        }
        catch
        {
            return Error.Validation("InvalidConditionJson", "ConditionJson must be valid JSON.");
        }

        // 6. Decrypt optional EditionCategoryId
        Guid? categoryId = null;
        if (!string.IsNullOrEmpty(request.EditionCategoryId))
        {
            var g = _idEncryption.TryDecrypt(request.EditionCategoryId);
            if (g is null || g == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid category ID.");
            categoryId = g.Value;
        }

        // 7. Update fields (never touch RecommendedEditionId)
        entity.Name = request.Name.Trim();
        entity.EditionCategoryId = categoryId;
        entity.ConditionJson = request.ConditionJson;
        entity.RecommendedTierLevel = request.RecommendedTierLevel;
        entity.ScoreBonus = request.ScoreBonus;
        entity.ReasonEn = request.ReasonEn.Trim();
        entity.ReasonAr = request.ReasonAr.Trim();
        entity.Priority = request.Priority;

        _rulesRepo.Update(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
