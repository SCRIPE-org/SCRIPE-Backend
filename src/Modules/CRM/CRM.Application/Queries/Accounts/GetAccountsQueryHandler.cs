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
    private readonly ICrmContactDirectoryReadService _partyReadService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetAccountsQueryHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICrmContactPartyRefRepository contactRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService partyReadService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _accountRepository = accountRepository;
        _contactRepository = contactRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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
            CrmGrantEntityType.Account,
            ct
        );

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmAccountPartyRef>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            activeGrants
        );
        visibilityPredicate = CrmViewNarrowingComposer.ApplyNarrowing(
            visibilityPredicate,
            callerUserId.Value,
            callerTeamIds,
            activeGrants,
            _idEncryption,
            request.Scope,
            request.OwnerUserId,
            request.OwnerTeamId
        );

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var contactGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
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

        var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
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

        var restrictedFields =
            _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedAdmin
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var flsFlags = CrmAccountFlsHelper.ResolveFlags(restrictedFields);

        if (flsFlags.MaskTier && !string.IsNullOrWhiteSpace(request.TierCode))
        {
            return new PagedResult<CrmAccountDto>(Array.Empty<CrmAccountDto>(), 0, page, pageSize);
        }

        IReadOnlyCollection<Guid>? matchedPartyIds = null;
        var includeDisplayNameInSearch = !flsFlags.MaskNameEn && !flsFlags.MaskNameAr;
        var includeEmailInSearch = !flsFlags.MaskEmail;
        var includePhoneInSearch = !flsFlags.MaskPhone;
        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && _partyReadService is not null
            && (includeDisplayNameInSearch || includeEmailInSearch || includePhoneInSearch)
        )
        {
            try
            {
                matchedPartyIds = await _partyReadService.SearchContactIdsAsync(
                    request.Search.Trim(),
                    "Organization",
                    includeDisplayName: includeDisplayNameInSearch,
                    includeEmail: includeEmailInSearch,
                    includePhone: includePhoneInSearch,
                    maxResults: 500,
                    ct
                );
            }
            catch
            {
                // Graceful fallback to CRM attribute search if PartyKernel lookup fails
            }
        }

        var includeTierInSearch = !flsFlags.MaskTier;
        var includeNotesInSearch = !flsFlags.MaskNotes;
        var includeCurrencyInSearch = !flsFlags.MaskCurrency;
        if (
            !string.IsNullOrWhiteSpace(request.Search)
            && matchedPartyIds is not { Count: > 0 }
            && !includeTierInSearch
            && !includeNotesInSearch
            && !includeCurrencyInSearch
        )
        {
            return new PagedResult<CrmAccountDto>(Array.Empty<CrmAccountDto>(), 0, page, pageSize);
        }

        var effectiveSortBy = CrmAccountFlsHelper.NeutralizeSortBy(request.SortBy, flsFlags);

        IReadOnlyList<CrmAccountPartyRef> items;
        int totalCount;
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>? preResolvedSummaries = null;
        IReadOnlyDictionary<Guid, int>? preComputedContactCounts = null;
        IReadOnlyDictionary<Guid, int>? preComputedOppCounts = null;

        if (CrmAccountCountSortingHelper.IsCountSortKey(effectiveSortBy))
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
                    effectiveSortBy,
                    request.SortDirection,
                    ct,
                    includeTierInSearch,
                    includeNotesInSearch,
                    includeCurrencyInSearch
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
                    effectiveSortBy,
                    request.SortDirection,
                    ct,
                    includeTierInSearch,
                    includeNotesInSearch,
                    includeCurrencyInSearch
                );
        }

        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> partySummaries = preResolvedSummaries
            ?? new Dictionary<Guid, CrmContactMaskedSummaryDto>();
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

        IReadOnlyDictionary<Guid, int> contactCountsByAccount = preComputedContactCounts
            ?? new Dictionary<Guid, int>();
        IReadOnlyDictionary<Guid, int> oppCountsByAccount = preComputedOppCounts
            ?? new Dictionary<Guid, int>();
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
                    oppCount,
                    isReplay: false,
                    restrictedFields: restrictedFields
                )
            );
        }

        return new PagedResult<CrmAccountDto>(dtos, totalCount, page, pageSize);
    }
}
