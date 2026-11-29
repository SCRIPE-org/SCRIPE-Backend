using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateAnswerOption"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateAnswerOptionCommandHandler
    : IRequestHandler<UpdateAnswerOptionCommand, Result>
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateAnswerOptionCommandHandler(
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateAnswerOptionCommand request, CancellationToken ct)
    {
        var decryptedQuestionId = _idEncryption.TryDecrypt(request.QuestionId);
        if (decryptedQuestionId is null || decryptedQuestionId == Guid.Empty)
            return Error.Validation("invalid_question_id", "Invalid question ID.");
        var questionId = decryptedQuestionId.Value;

        var decryptedOptionId = _idEncryption.TryDecrypt(request.OptionId);
        if (decryptedOptionId is null || decryptedOptionId == Guid.Empty)
            return Error.Validation("invalid_option_id", "Invalid option ID.");
        var optionId = decryptedOptionId.Value;

        var option = await _optionRepo.GetByIdAsync(optionId, ct);
        if (option is null)
            return Error.NotFound("option_not_found", "Answer option not found.");

        if (option.OnboardingQuestionId != questionId)
            return Error.Conflict(
                "option_question_mismatch",
                "Answer option does not belong to this question."
            );

        var valueTrimmed = request.Value.Trim().ToLowerInvariant();

        if (!string.Equals(option.Value, valueTrimmed, StringComparison.Ordinal))
        {
            var duplicate = await _optionRepo.GetByValueAsync(
                option.OnboardingQuestionId,
                valueTrimmed,
                ct
            );
            if (duplicate is not null && duplicate.Id != optionId)
                return Error.Conflict(
                    "option_value_exists",
                    $"Another option with value '{valueTrimmed}' already exists."
                );
        }

        option.Value = valueTrimmed;
        option.LabelEn = request.LabelEn.Trim();
        option.LabelAr = request.LabelAr.Trim();
        option.SublabelEn = request.SublabelEn?.Trim();
        option.SublabelAr = request.SublabelAr?.Trim();
        option.IconKey = request.IconKey?.Trim();
        option.SignalWeight = request.SignalWeight;
        option.RelevanceBoost = request.RelevanceBoost;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
