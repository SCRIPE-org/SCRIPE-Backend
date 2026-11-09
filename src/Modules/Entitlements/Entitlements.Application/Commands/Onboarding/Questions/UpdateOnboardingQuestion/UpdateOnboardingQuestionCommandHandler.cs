using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;

/// <summary>
/// Handler for updating an existing OnboardingQuestion and syncing its answer options.
/// </summary>
public sealed class UpdateOnboardingQuestionCommandHandler
    : IRequestHandler<UpdateOnboardingQuestionCommand, Result>
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateOnboardingQuestionCommandHandler(
        IOnboardingQuestionRepository questionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _questionRepo = questionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateOnboardingQuestionCommand request, CancellationToken ct)
    {
        // 1. Decrypt ID
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("onboarding question") }]
            );
        }
        var id = decryptedId.Value;

        // 2. Load entity with options
        var entity = await _questionRepo
            .AsQueryable()
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted, ct);

        if (entity is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("onboarding question"));
        }

        // 3. System-key protection
        if (
            entity.IsSystem
            && !string.Equals(request.Key, entity.Key, StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation("SystemKey", "Cannot change the key of a system question.");
        }

        // 4. Uniqueness check on Key
        if (await _questionRepo.KeyExistsAsync(request.Key, id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("onboarding question key")
            );
        }

        // 5. Parse QuestionType enum
        if (!Enum.TryParse<QuestionType>(request.QuestionType, ignoreCase: true, out var qType))
        {
            return Error.Validation(
                "InvalidQuestionType",
                "QuestionType must be SingleSelect or MultiSelect."
            );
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

        // 7. Update scalar fields
        entity.Key = request.Key.Trim();
        entity.EditionCategoryId = categoryId;
        entity.QuestionType = qType;
        entity.MinSelections = request.MinSelections;
        entity.MaxSelections = request.MaxSelections;
        entity.IsRequired = request.IsRequired;
        entity.SortOrder = request.SortOrder;
        entity.DependsOnQuestionKey = request.DependsOnQuestionKey?.Trim();
        entity.DependsOnAnswerValue = request.DependsOnAnswerValue?.Trim();
        entity.LabelEn = request.LabelEn.Trim();
        entity.LabelAr = request.LabelAr.Trim();
        entity.HintEn = request.HintEn?.Trim();
        entity.HintAr = request.HintAr?.Trim();
        entity.IconKey = request.IconKey?.Trim();

        // 8. Sync options
        var requestValues = request
            .Options.Select(o => o.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Soft-delete options not present in the new list
        foreach (
            var opt in entity.Options.Where(o => !requestValues.Contains(o.Value) && !o.IsDeleted)
        )
        {
            opt.IsDeleted = true;
            opt.IsActive = false;
        }

        // Update existing / add new
        foreach (var optReq in request.Options)
        {
            var existing = entity.Options.FirstOrDefault(o =>
                string.Equals(o.Value, optReq.Value, StringComparison.OrdinalIgnoreCase)
                && !o.IsDeleted
            );

            if (existing is not null)
            {
                existing.LabelEn = optReq.LabelEn;
                existing.LabelAr = optReq.LabelAr;
                existing.SublabelEn = optReq.SublabelEn;
                existing.SublabelAr = optReq.SublabelAr;
                existing.IconKey = optReq.IconKey;
                existing.SortOrder = optReq.SortOrder;
                existing.SignalWeight = optReq.SignalWeight;
            }
            else
            {
                entity.Options.Add(
                    new OnboardingAnswerOption
                    {
                        Id = Guid.NewGuid(),
                        OnboardingQuestionId = entity.Id,
                        Value = optReq.Value,
                        LabelEn = optReq.LabelEn,
                        LabelAr = optReq.LabelAr,
                        SublabelEn = optReq.SublabelEn,
                        SublabelAr = optReq.SublabelAr,
                        IconKey = optReq.IconKey,
                        SortOrder = optReq.SortOrder,
                        SignalWeight = optReq.SignalWeight,
                        IsActive = true,
                    }
                );
            }
        }

        _questionRepo.Update(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
