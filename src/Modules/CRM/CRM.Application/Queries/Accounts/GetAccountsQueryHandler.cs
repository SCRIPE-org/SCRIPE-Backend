using System.Linq.Expressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Handles <see cref="GetAccountsQuery"/> with D4 visibility filtering and PartyKernel summary hydration.
/// </summary>
public sealed class GetAccountsQueryHandler
    : IRequestHandler<GetAccountsQuery, Result<PagedResult<CrmAccountDto>>>
{
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;

    public GetAccountsQueryHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICrmContactPartyRefRepository contactRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService
    )
    {
        _accountRepository = accountRepository;
        _contactRepository = contactRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
    }

    public async Task<Result<PagedResult<CrmAccountDto>>> Handle(
        GetAccountsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.accounts.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.accounts.read."
            );
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmAccountPartyRef>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            activeGrants
        );

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var contactGrants =
            await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Contact,
                ct
            ) ?? activeGrants;
        var contactVisibilityPred = _visibilityPolicy.BuildVisibilityPredicate<CrmContactPartyRef>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            contactGrants
        );

        var oppGrants =
            await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                callerUserId.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            ) ?? activeGrants;
        var oppVisibilityPred = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            oppGrants
        );

        Expression<Func<CrmContactPartyRef, bool>> baseContactFilter = c =>
            c.TenantId == tenantId.Value && !c.IsDeleted;
        var combinedContactFilter = CrmDisplayNameResolutionHelper.CombineAnd(
            baseContactFilter,
            contactVisibilityPred
        );

        Expression<Func<CrmOpportunity, bool>> baseOppFilter = o =>
            o.TenantId == tenantId.Value && !o.IsDeleted;
        var combinedOppFilter = CrmDisplayNameResolutionHelper.CombineAnd(
            baseOppFilter,
            oppVisibilityPred
        );

        IReadOnlyCollection<Guid>? matchedPartyIds = null;
        if (!string.IsNullOrWhiteSpace(request.Search) && _partyReadService is not null)
        {
            try
            {
                matchedPartyIds = await _partyReadService.SearchPartyIdsAsync(
                    request.Search.Trim(),
                    "Organization",
                    includeDisplayName: true,
                    includeEmail: true,
                    includePhone: true,
                    maxResults: 500,
                    ct
                );
            }
            catch
            {
                // Graceful fallback to CRM attribute search if PartyKernel lookup fails
            }
        }

        IReadOnlyList<CrmAccountPartyRef> items;
        int totalCount;
        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>? preResolvedSummaries = null;
        IReadOnlyDictionary<Guid, int>? preComputedContactCounts = null;
        IReadOnlyDictionary<Guid, int>? preComputedOppCounts = null;

        if (CrmAccountCountSortingHelper.IsCountSortKey(request.SortBy))
        {
            (items, totalCount, preComputedContactCounts, preComputedOppCounts) =
                await CrmAccountCountSortingHelper.FetchSortedByVisibleCountAsync(
                    _accountRepository,
                    _contactRepository,
                    _opportunityRepository,
                    page,
                    pageSize,
                    visibilityPredicate,
                    request.Search,
                    request.TierCode,
                    matchedPartyIds,
                    combinedContactFilter,
                    combinedOppFilter,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );
        }
        else
        {
            (items, totalCount, preResolvedSummaries) =
                await CrmPartyNameSortingHelper.FetchAccountsPageAsync(
                    _accountRepository,
                    _partyReadService,
                    page,
                    pageSize,
                    visibilityPredicate,
                    request.Search,
                    request.TierCode,
                    matchedPartyIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );
        }

        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto> partySummaries =
            preResolvedSummaries ?? new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
        if (preResolvedSummaries == null)
        {
            var partyIds = items
                .Where(a => a.PartyId != Guid.Empty)
                .Select(a => a.PartyId)
                .Distinct()
                .ToList();
            try
            {
                partySummaries = await CrmDisplayNameResolutionHelper.BatchResolvePartiesAsync(
                    _partyReadService,
                    partyIds,
                    ct
                );
            }
            catch
            {
                // Graceful fallback if PartyKernel service is unavailable
            }
        }

        var accountIds = items.Select(a => a.Id).Where(id => id != Guid.Empty).Distinct().ToList();

        IReadOnlyDictionary<Guid, int> contactCountsByAccount =
            preComputedContactCounts ?? new Dictionary<Guid, int>();
        IReadOnlyDictionary<Guid, int> oppCountsByAccount =
            preComputedOppCounts ?? new Dictionary<Guid, int>();
        if (accountIds.Count > 0)
        {
            if (preComputedContactCounts == null)
            {
                contactCountsByAccount = await _contactRepository.CountByAccountIdsAsync(
                    accountIds,
                    combinedContactFilter,
                    ct
                );
            }

            if (preComputedOppCounts == null)
            {
                oppCountsByAccount = await _opportunityRepository.CountByAccountIdsAsync(
                    accountIds,
                    combinedOppFilter,
                    ct
                );
            }
        }

        var dtos = new List<CrmAccountDto>(items.Count);
        foreach (var account in items)
        {
            partySummaries.TryGetValue(account.PartyId, out var partySummary);
            var contactCount = contactCountsByAccount.GetValueOrDefault(account.Id);
            var oppCount = oppCountsByAccount.GetValueOrDefault(account.Id);

            dtos.Add(
                CrmAccountDtoMapper.MapToDto(
                    account,
                    _idEncryption,
                    partySummary,
                    contactCount,
                    oppCount
                )
            );
        }

        return new PagedResult<CrmAccountDto>(dtos, totalCount, page, pageSize);
    }
}
