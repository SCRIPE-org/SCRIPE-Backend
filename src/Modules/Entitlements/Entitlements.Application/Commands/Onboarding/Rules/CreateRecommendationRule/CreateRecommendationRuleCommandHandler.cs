using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.Rules.CreateRecommendationRule;

/// <summary>
/// Handler for creating a new RecommendationRule.
/// </summary>
public sealed class CreateRecommendationRuleCommandHandler
    : IRequestHandler<CreateRecommendationRuleCommand, Result<string>>
{
    private readonly IRecommendationRuleRepository _rulesRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateRecommendationRuleCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateRecommendationRuleCommand request,
        CancellationToken ct
    )
    {
        // 1. Uniqueness check on Name
        if (await _rulesRepo.NameExistsAsync(request.Name, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("recommendation rule")
            );
        }

        // 2. Validate ConditionJson
        try
        {
            JsonDocument.Parse(request.ConditionJson);
        }
        catch
        {
            return Error.Validation("InvalidConditionJson", "ConditionJson must be valid JSON.");
        }

        // 3. Decrypt optional EditionCategoryId
        Guid? categoryId = null;
        if (!string.IsNullOrEmpty(request.EditionCategoryId))
        {
            var decryptedG = _idEncryption.TryDecrypt(request.EditionCategoryId);
            if (decryptedG is null || decryptedG == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid category ID.");
            var g = decryptedG.Value;
            categoryId = g;
        }

        // 4. Build entity (RecommendedEditionId always null per spec)
        var rule = new RecommendationRule
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            EditionCategoryId = categoryId,
            ConditionJson = request.ConditionJson,
            RecommendedTierLevel = request.RecommendedTierLevel,
            RecommendedEditionId = null,
            ScoreBonus = request.ScoreBonus,
            ReasonEn = request.ReasonEn.Trim(),
            ReasonAr = request.ReasonAr.Trim(),
            Priority = request.Priority,
            IsSystem = false,
            IsActive = true,
        };

        // 5. Persist
        await _rulesRepo.AddAsync(rule, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(rule.Id);
    }
}
