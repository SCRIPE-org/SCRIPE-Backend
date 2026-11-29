using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteAnswerOption"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteAnswerOptionCommandHandler
    : IRequestHandler<DeleteAnswerOptionCommand, Result>
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public DeleteAnswerOptionCommandHandler(
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteAnswerOptionCommand request, CancellationToken ct)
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

        option.IsDeleted = true;
        option.IsActive = false;
        _optionRepo.Update(option);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
