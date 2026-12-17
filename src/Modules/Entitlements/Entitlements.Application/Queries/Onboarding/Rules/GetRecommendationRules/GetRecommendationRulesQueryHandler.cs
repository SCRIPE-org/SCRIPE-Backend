using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.Rules.GetRecommendationRules;

/// <summary>
/// Handler for retrieving a paginated list of RecommendationRules for admin management.
/// </summary>
public sealed class GetRecommendationRulesQueryHandler
    : IRequestHandler<
        GetRecommendationRulesQuery,
        Result<PagedResult<AdminRecommendationRuleListResponse>>
    >
{
    private readonly IRecommendationRuleRepository _rulesRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetRecommendationRulesQueryHandler(
        IRecommendationRuleRepository rulesRepo,
        IIdEncryptionService idEncryption
    )
    {
        _rulesRepo = rulesRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<AdminRecommendationRuleListResponse>>> Handle(
        GetRecommendationRulesQuery request,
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

        var (items, totalCount) = await _rulesRepo.GetAdminPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            categoryId,
            request.IsSystem,
            ct
        );

        var dtos = items
            .Select(r => new AdminRecommendationRuleListResponse(
                Id: _idEncryption.Encrypt(r.Id),
                Name: r.Name,
                EditionCategoryId: r.EditionCategoryId.HasValue
                    ? _idEncryption.Encrypt(r.EditionCategoryId.Value)
                    : null,
                RecommendedTierLevel: r.RecommendedTierLevel,
                ScoreBonus: r.ScoreBonus,
                Priority: r.Priority,
                IsSystem: r.IsSystem,
                IsActive: r.IsActive,
                CreatedAt: r.CreatedAt
            ))
            .ToList();

        return new PagedResult<AdminRecommendationRuleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
