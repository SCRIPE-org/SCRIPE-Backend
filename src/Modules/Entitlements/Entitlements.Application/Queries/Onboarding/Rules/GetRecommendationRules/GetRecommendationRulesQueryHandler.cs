using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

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

        var query = _rulesRepo.AsNoTracking().Where(r => !r.IsDeleted);

        // Apply optional filters
        if (categoryId.HasValue)
            query = query.Where(r => r.EditionCategoryId == categoryId);

        if (request.IsSystem.HasValue)
            query = query.Where(r => r.IsSystem == request.IsSystem.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = $"%{request.Search}%";
            query = query.Where(r =>
                EF.Functions.Like(r.Name, search)
                || EF.Functions.Like(r.ReasonEn, search)
                || EF.Functions.Like(r.ReasonAr, search)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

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
