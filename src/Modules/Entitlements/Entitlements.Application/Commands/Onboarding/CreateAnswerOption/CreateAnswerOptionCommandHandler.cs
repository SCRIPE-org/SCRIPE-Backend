using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.CreateAnswerOption;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateAnswerOption"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateAnswerOptionCommandHandler
    : IRequestHandler<CreateAnswerOptionCommand, Result<string>>
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public CreateAnswerOptionCommandHandler(
        IOnboardingQuestionRepository questionRepo,
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _questionRepo = questionRepo;
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateAnswerOptionCommand request,
        CancellationToken ct
    )
    {
        var decryptedQuestionId = _idEncryption.TryDecrypt(request.QuestionId);
        if (decryptedQuestionId is null || decryptedQuestionId == Guid.Empty)
            return Error.Validation("invalid_question_id", "Invalid question ID.");
        var questionId = decryptedQuestionId.Value;

        var question = await _questionRepo.GetByIdAsync(questionId, ct);
        if (question is null)
            return Error.NotFound("question_not_found", "Onboarding question not found.");

        var valueTrimmed = request.Value.Trim().ToLowerInvariant();
        var duplicate = await _optionRepo.GetByValueAsync(questionId, valueTrimmed, ct);
        if (duplicate is not null)
            return Error.Conflict(
                "option_value_exists",
                $"An option with value '{valueTrimmed}' already exists for this question."
            );

        var existing = await _optionRepo.GetByQuestionAsync(questionId, ct);
        var nextSort = existing.Count == 0 ? 0 : existing.Max(o => o.SortOrder) + 10;

        var option = new OnboardingAnswerOption
        {
            Id = Guid.NewGuid(),
            OnboardingQuestionId = questionId,
            Value = valueTrimmed,
            LabelEn = request.LabelEn.Trim(),
            LabelAr = request.LabelAr.Trim(),
            SublabelEn = request.SublabelEn?.Trim(),
            SublabelAr = request.SublabelAr?.Trim(),
            IconKey = request.IconKey?.Trim(),
            SortOrder = nextSort,
            SignalWeight = request.SignalWeight,
            RelevanceBoost = request.RelevanceBoost,
        };

        await _optionRepo.AddAsync(option, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(option.Id));
    }
}
