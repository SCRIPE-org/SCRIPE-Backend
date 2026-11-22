using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderAnswerOptions"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderAnswerOptionsCommandHandler
    : IRequestHandler<ReorderAnswerOptionsCommand, Result>
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public ReorderAnswerOptionsCommandHandler(
        IOnboardingAnswerOptionRepository optionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _optionRepo = optionRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(ReorderAnswerOptionsCommand request, CancellationToken ct)
    {
        var decryptedQuestionId = _idEncryption.TryDecrypt(request.QuestionId);
        if (decryptedQuestionId is null || decryptedQuestionId == Guid.Empty)
            return Error.Validation("invalid_question_id", "Invalid question ID.");
        var questionId = decryptedQuestionId.Value;

        if (request.OrderedOptionIds.Count == 0)
            return Error.Validation("option_order_empty", "At least one option ID is required.");

        var requestedIds = new List<Guid>(request.OrderedOptionIds.Count);
        var seen = new HashSet<Guid>();

        foreach (var encryptedId in request.OrderedOptionIds)
        {
            var decryptedOptionId = _idEncryption.TryDecrypt(encryptedId);
            if (decryptedOptionId is null || decryptedOptionId == Guid.Empty)
                return Error.Validation("invalid_option_id", "One or more option IDs are invalid.");
            var optionId = decryptedOptionId.Value;

            if (!seen.Add(optionId))
                return Error.Validation(
                    "duplicate_option_id",
                    "Option order contains duplicate IDs."
                );

            requestedIds.Add(optionId);
        }

        var options = await _optionRepo.GetTrackedByQuestionAsync(questionId, ct);
        if (options.Count == 0)
            return Error.NotFound(
                "question_options_not_found",
                "No active options were found for this question."
            );

        if (options.Count != requestedIds.Count)
            return Error.Conflict(
                "option_order_mismatch",
                "Option order is stale. Refresh and retry."
            );

        var optionsById = options.ToDictionary(o => o.Id);
        if (requestedIds.Any(id => !optionsById.ContainsKey(id)))
            return Error.Conflict(
                "option_order_mismatch",
                "Option order contains unknown or deleted options."
            );

        for (var i = 0; i < requestedIds.Count; i++)
        {
            optionsById[requestedIds[i]].SortOrder = i;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
