using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Entitlements.Application.Services;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetLtvByEdition;

/// <summary>
/// Handler for GetLtvByEditionQuery — LTV prediction per edition.
/// LTV = Average Monthly Revenue × Average Lifetime (months).
/// Requires minimum 3 months data and 10 subscriptions per edition.
/// </summary>
public sealed class GetLtvByEditionQueryHandler
    : IRequestHandler<GetLtvByEditionQuery, Result<LtvAnalysisResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public GetLtvByEditionQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        ITenantInfoResolver tenantInfoResolver,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _tenantInfoResolver = tenantInfoResolver;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<LtvAnalysisResponse>> Handle(
        GetLtvByEditionQuery request,
        CancellationToken ct
    )
    {
        if (request.TenantId.HasValue)
        {
            var accessError = await EntitlementsTenantAccessGuard.EnsureCanAccessTenantAsync(
                request.TenantId.Value,
                _permissionChecker,
                _currentUser,
                ct
            );
            if (accessError is not null)
                return accessError;
        }
        else
        {
            var platformError = EntitlementsTenantAccessGuard.EnsurePlatformScope(
                _permissionChecker,
                _currentUser
            );
            if (platformError is not null)
                return platformError;
        }

        var now = DateTime.UtcNow;
        var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var allSubs = (await _subscriptionRepo.GetAllSubscriptionsAsync(ct))
            .Where(s =>
                s.Edition?.Scope != EditionScope.Internal && !internalIds.Contains(s.TenantId)
            )
            .ToList();

        // Filter to specific tenant if requested
        var subs = request.TenantId.HasValue
            ? allSubs.Where(s => s.TenantId == request.TenantId.Value).ToList()
            : allSubs;

        // Group by commercial editions only
        var (editions, _) = await _editionRepo.GetPagedAsync(1, 1000, ct: ct);
        var editionMap = editions.Where(e => !e.IsInternal).ToDictionary(e => e.Id, e => e.Name);
        var editionGroups = subs.Where(s => editionMap.ContainsKey(s.EditionId))
            .GroupBy(s => s.EditionId)
            .ToList();

        var editionLtvs = new List<EditionLtv>();

        foreach (var group in editionGroups)
        {
            var editionId = group.Key;
            var editionName = editionMap.GetValueOrDefault(editionId, "Unknown");
            var subsList = group.ToList();

            // Minimum threshold check
            var minMonths = 3;
            var minSubs = 10;
            var hasEnoughData = subsList.Count >= minSubs;

            if (!hasEnoughData)
            {
                editionLtvs.Add(
                    new EditionLtv(
                        _idEncryption.Encrypt(editionId),
                        editionName,
                        0,
                        0,
                        0,
                        subsList.Count,
                        true
                    )
                );
                continue;
            }

            // Calculate average lifetime (months)
            var lifetimes = subsList
                .Select(s =>
                {
                    var end = s.EndDate ?? now;
                    return Math.Max(1, (end - s.StartDate).TotalDays / 30.0);
                })
                .ToList();

            var avgLifetime = (decimal)lifetimes.Average();
            var hasMinDuration = avgLifetime >= minMonths;

            if (!hasMinDuration)
            {
                editionLtvs.Add(
                    new EditionLtv(
                        _idEncryption.Encrypt(editionId),
                        editionName,
                        0,
                        0,
                        0,
                        subsList.Count,
                        true
                    )
                );
                continue;
            }

            // Calculate average monthly revenue (using TotalAmountUsd for normalization)
            var avgMonthlyRevenue = subsList.Average(s =>
            {
                var months = Math.Max(
                    1,
                    (decimal)((s.EndDate ?? now) - s.StartDate).TotalDays / 30m
                );
                return s.TotalAmountUsd / months;
            });

            var avgLtv = Math.Round(avgMonthlyRevenue * avgLifetime, 2);

            editionLtvs.Add(
                new EditionLtv(
                    _idEncryption.Encrypt(editionId),
                    editionName,
                    avgLtv,
                    Math.Round(avgMonthlyRevenue, 2),
                    Math.Round(avgLifetime, 1),
                    subsList.Count,
                    false
                )
            );
        }

        return Result.Success<LtvAnalysisResponse>(
            new LtvAnalysisResponse
            {
                Editions = editionLtvs.OrderByDescending(e => e.AverageLtv).ToList(),
            }
        );
    }
}
