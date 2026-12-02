using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateAnswerOptionConditions"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateAnswerOptionConditionsCommandHandler
    : IRequestHandler<UpdateAnswerOptionConditionsCommand, Result>
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateAnswerOptionConditionsCommandHandler(
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(
        UpdateAnswerOptionConditionsCommand request,
        CancellationToken ct
    )
    {
        var decryptedOptionId = _idEncryption.TryDecrypt(request.OptionId);
        if (decryptedOptionId is null || decryptedOptionId == Guid.Empty)
            return Error.Validation("invalid_option_id", "Invalid option ID.");
        var optionId = decryptedOptionId.Value;

        var option = await _optionRepo.GetWithConditionsAsync(optionId, ct);
        if (option is null)
            return Error.NotFound("option_not_found", "Answer option not found.");

        // Remove existing conditions (EF will handle the orphan removal via cascade)
        option.Conditions.Clear();

        foreach (var dto in request.Conditions)
        {
            if (string.IsNullOrWhiteSpace(dto.DependsOnQuestionKey))
                continue;

            if (
                !Enum.TryParse<ConditionMatchMode>(
                    dto.MatchMode,
                    ignoreCase: true,
                    out var matchMode
                )
            )
                matchMode = ConditionMatchMode.AnyOf;

            option.Conditions.Add(
                new OnboardingAnswerOptionCondition
                {
                    Id = Guid.NewGuid(),
                    AnswerOptionId = optionId,
                    DependsOnQuestionKey = dto.DependsOnQuestionKey.Trim(),
                    MatchValues = dto
                        .MatchValues.Where(v => !string.IsNullOrWhiteSpace(v))
                        .ToList(),
                    MatchMode = matchMode,
                }
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
