using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestions;

/// <summary>
/// Handler for retrieving a paginated list of OnboardingQuestions for admin management.
/// </summary>
public sealed class GetOnboardingQuestionsQueryHandler
    : IRequestHandler<
        GetOnboardingQuestionsQuery,
        Result<PagedResult<AdminOnboardingQuestionListResponse>>
    >
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetOnboardingQuestionsQueryHandler(
        IOnboardingQuestionRepository questionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _questionRepo = questionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<AdminOnboardingQuestionListResponse>>> Handle(
        GetOnboardingQuestionsQuery request,
        CancellationToken ct
    )
    {
        // Decrypt optional CategoryId
        Guid? categoryId = null;
        if (!string.IsNullOrEmpty(request.CategoryId))
        {
            var decryptedG = _idEncryption.TryDecrypt(request.CategoryId);
            if (decryptedG is null || decryptedG == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid category ID.");
            var g = decryptedG.Value;
            categoryId = g;
        }

        var (items, totalCount) = await _questionRepo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            categoryId,
            request.IncludeInactive,
            ct
        );

        var dtos = items
            .Select(q => new AdminOnboardingQuestionListResponse(
                Id: _idEncryption.Encrypt(q.Id),
                Key: q.Key,
                EditionCategoryId: q.EditionCategoryId.HasValue
                    ? _idEncryption.Encrypt(q.EditionCategoryId.Value)
                    : null,
                QuestionType: q.QuestionType.ToString(),
                SortOrder: q.SortOrder,
                LabelEn: q.LabelEn,
                LabelAr: q.LabelAr,
                IsRequired: q.IsRequired,
                IsSystem: q.IsSystem,
                IsActive: q.IsActive,
                CreatedAt: q.CreatedAt
            ))
            .ToList();

        return new PagedResult<AdminOnboardingQuestionListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
