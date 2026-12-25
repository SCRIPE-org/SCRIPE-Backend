using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Contacts;

/// <summary>
/// Handles <see cref="GetContactsQuery"/> with tenant isolation and record visibility filtering.
/// </summary>
public sealed class GetContactsQueryHandler
    : IRequestHandler<GetContactsQuery, Result<PagedResult<CrmContactDto>>>
{
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmContactDirectoryReadService _partyReadService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetContactsQueryHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService partyReadService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PagedResult<CrmContactDto>>> Handle(
        GetContactsQuery request,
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
            !_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.contacts.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.contacts.read."
            );
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            CrmGrantEntityType.Contact,
            ct
        );

        Guid? primaryAccountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            primaryAccountId = _idEncryption.TryDecrypt(request.AccountId);
            if (!primaryAccountId.HasValue || primaryAccountId.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The provided account identifier is invalid."
                );
            }

            var account = await _accountRepository.GetByIdAsync(primaryAccountId.Value, ct);
            if (
                account == null
                || account.TenantId != tenantId.Value
                || account.IsDeleted
                || !_visibilityPolicy.IsVisible(
                    account,
                    tenantId.Value,
                    callerUserId.Value,
                    callerTeamIds,
                    activeGrants
                )
            )
            {
                return Error.NotFound(
                    "CRM_ACCOUNT_NOT_FOUND",
                    "The specified commercial account does not exist or is out of scope."
                );
            }
        }

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmContactPartyRef>(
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

        var restrictedFields = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.contacts", ct)
            : (IReadOnlyCollection<string>)Array.Empty<string>();
        var isEmailRestricted = restrictedFields.Contains(
            "email",
            StringComparer.OrdinalIgnoreCase
        );
        var isPhoneRestricted = restrictedFields.Contains(
            "phone",
            StringComparer.OrdinalIgnoreCase
        );
        var isNotesRestricted = restrictedFields.Contains(
            "commercialNotes",
            StringComparer.OrdinalIgnoreCase
        );
        var isJobTitleRestricted =
            restrictedFields.Contains("jobTitleSnapshot", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("jobTitle", StringComparer.OrdinalIgnoreCase);
        var isDeptRestricted =
            restrictedFields.Contains("departmentName", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("department", StringComparer.OrdinalIgnoreCase);

        IReadOnlyCollection<Guid>? matchedPartyIds = null;
        if (!string.IsNullOrWhiteSpace(request.Search) && _partyReadService is not null)
        {
            try
            {
                matchedPartyIds = await _partyReadService.SearchContactIdsAsync(
                    request.Search.Trim(),
                    "Person",
                    includeDisplayName: true,
                    includeEmail: !isEmailRestricted,
                    includePhone: !isPhoneRestricted,
                    maxResults: 500,
                    ct
                );
            }
            catch
            {
                // Graceful fallback to CRM attribute search if PartyKernel lookup fails
            }
        }

        var normalizedSortKey = request.SortBy?.Trim().ToLowerInvariant();
        var effectiveSortBy =
            (normalizedSortKey == "jobtitlesnapshot" && isJobTitleRestricted)
            || (normalizedSortKey == "departmentname" && isDeptRestricted)
                ? null
                : request.SortBy;

        var (items, totalCount) = await CrmPartyNameSortingHelper.FetchContactsPageAsync(
            _contactRepository,
            _partyReadService,
            page,
            pageSize,
            visibilityPredicate,
            request.Search,
            primaryAccountId,
            matchedPartyIds,
            effectiveSortBy,
            request.SortDirection,
            ct
        );

        var accountIds = items
            .Where(c => c.PrimaryAccountId.HasValue && c.PrimaryAccountId.Value != Guid.Empty)
            .Select(c => c.PrimaryAccountId!.Value)
            .Distinct()
            .ToList();

        var accountsById = new Dictionary<Guid, CrmAccountPartyRef>();
        if (accountIds.Count > 0)
        {
            var batchAccounts = await _accountRepository.GetByIdsAsync(accountIds, ct);
            foreach (var kvp in batchAccounts)
            {
                if (kvp.Value.TenantId == tenantId.Value && !kvp.Value.IsDeleted)
                {
                    accountsById[kvp.Key] = kvp.Value;
                }
            }

            foreach (var accId in accountIds)
            {
                if (!accountsById.ContainsKey(accId))
                {
                    var fallbackAcc = await _accountRepository.GetByIdAsync(accId, ct);
                    if (
                        fallbackAcc != null
                        && fallbackAcc.TenantId == tenantId.Value
                        && !fallbackAcc.IsDeleted
                    )
                    {
                        accountsById[accId] = fallbackAcc;
                    }
                }
            }
        }

        var personPartyIds = items
            .Where(c => c.PersonPartyId != Guid.Empty)
            .Select(c => c.PersonPartyId)
            .Distinct()
            .ToList();

        var allPartyIds = new HashSet<Guid>(personPartyIds);
        foreach (var acc in accountsById.Values)
        {
            if (acc.PartyId != Guid.Empty)
            {
                allPartyIds.Add(acc.PartyId);
            }
        }

        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> partySummaries =
            new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>> contactPointsByParty =
            new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        try
        {
            partySummaries = await CrmDisplayNameResolutionHelper.BatchResolvePartiesAsync(
                _partyReadService,
                allPartyIds,
                ct
            );
            if (!(isEmailRestricted && isPhoneRestricted) && personPartyIds.Count > 0)
            {
                contactPointsByParty =
                    await CrmDisplayNameResolutionHelper.BatchResolveContactPointsAsync(
                        _partyReadService,
                        personPartyIds,
                        ct
                    );
            }
        }
        catch
        {
            // Graceful fallback if PartyKernel service is unavailable
        }

        var dtos = new List<CrmContactDto>(items.Count);
        foreach (var contact in items)
        {
            partySummaries.TryGetValue(contact.PersonPartyId, out var personSummary);
            CrmContactMaskedSummaryDto? accountSummary = null;
            if (
                contact.PrimaryAccountId.HasValue
                && accountsById.TryGetValue(contact.PrimaryAccountId.Value, out var acc)
            )
            {
                partySummaries.TryGetValue(acc.PartyId, out accountSummary);
            }

            string? email = null;
            string? phone = null;
            if (contactPointsByParty.TryGetValue(contact.PersonPartyId, out var cps))
            {
                if (!isEmailRestricted)
                {
                    email = cps.FirstOrDefault(cp =>
                        cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase)
                    )?.Value;
                }
                if (!isPhoneRestricted)
                {
                    phone = cps.FirstOrDefault(cp =>
                        cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase)
                    )?.Value;
                }
            }

            var mapped = CrmContactDtoMapper.MapToDto(
                contact,
                _idEncryption,
                personSummary,
                accountSummary,
                email,
                phone
            );

            if (isJobTitleRestricted || isDeptRestricted || isNotesRestricted)
            {
                mapped = mapped with
                {
                    JobTitleSnapshot = isJobTitleRestricted ? null : mapped.JobTitleSnapshot,
                    DepartmentName = isDeptRestricted ? null : mapped.DepartmentName,
                    CommercialNotes = isNotesRestricted ? null : mapped.CommercialNotes,
                };
            }

            dtos.Add(mapped);
        }

        return new PagedResult<CrmContactDto>(dtos, totalCount, page, pageSize);
    }
}
