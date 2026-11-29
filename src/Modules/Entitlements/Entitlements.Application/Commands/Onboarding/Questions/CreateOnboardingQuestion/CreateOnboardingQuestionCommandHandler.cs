using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.Questions.CreateOnboardingQuestion;

/// <summary>
/// Handler for creating a new OnboardingQuestion with its answer options.
/// </summary>
public sealed class CreateOnboardingQuestionCommandHandler
    : IRequestHandler<CreateOnboardingQuestionCommand, Result<string>>
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateOnboardingQuestionCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateOnboardingQuestionCommand request,
        CancellationToken ct
    )
    {
        // 1. Uniqueness check on Key
        if (await _questionRepo.KeyExistsAsync(request.Key, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("onboarding question key")
            );
        }

        // 2. Parse QuestionType enum
        if (!Enum.TryParse<QuestionType>(request.QuestionType, ignoreCase: true, out var qType))
        {
            return Error.Validation(
                "InvalidQuestionType",
                "QuestionType must be SingleSelect or MultiSelect."
            );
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

        // 4. Build the entity
        var questionId = Guid.NewGuid();

        var options = request
            .Options.Select(o => new OnboardingAnswerOption
            {
                Id = Guid.NewGuid(),
                OnboardingQuestionId = questionId,
                Value = o.Value,
                LabelEn = o.LabelEn,
                LabelAr = o.LabelAr,
                SublabelEn = o.SublabelEn,
                SublabelAr = o.SublabelAr,
                IconKey = o.IconKey,
                SortOrder = o.SortOrder,
                SignalWeight = o.SignalWeight,
                IsActive = true,
            })
            .ToList();

        var question = new OnboardingQuestion
        {
            Id = questionId,
            Key = request.Key.Trim(),
            EditionCategoryId = categoryId,
            QuestionType = qType,
            MinSelections = request.MinSelections,
            MaxSelections = request.MaxSelections,
            IsRequired = request.IsRequired,
            SortOrder = request.SortOrder,
            DependsOnQuestionKey = request.DependsOnQuestionKey?.Trim(),
            DependsOnAnswerValue = request.DependsOnAnswerValue?.Trim(),
            LabelEn = request.LabelEn.Trim(),
            LabelAr = request.LabelAr.Trim(),
            HintEn = request.HintEn?.Trim(),
            HintAr = request.HintAr?.Trim(),
            IconKey = request.IconKey?.Trim(),
            IsSystem = false,
            IsActive = true,
            Options = options,
        };

        // 5. Persist
        await _questionRepo.AddAsync(question, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(question.Id);
    }
}
