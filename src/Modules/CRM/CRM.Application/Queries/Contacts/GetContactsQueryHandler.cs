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
    private readonly ICrmPersonContactRefRepository _contactRepository;
    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetContactsQueryHandler(
        ICrmPersonContactRefRepository contactRepository,
        ICrmAccountContactRefRepository accountRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService contactReadService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _contactReadService = contactReadService;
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
            !_currentUser.IsSystemProtectedUser && !_currentUser.HasPermission("crm.contacts.read")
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

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmPersonContactRef>(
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

        IReadOnlyCollection<Guid>? matchedContactIds = null;
        if (!string.IsNullOrWhiteSpace(request.Search) && _contactReadService is not null)
        {
            try
            {
                matchedContactIds = await _contactReadService.SearchContactIdsAsync(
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
                // Graceful fallback to CRM attribute search if Contacts lookup fails
            }
        }

        var normalizedSortKey = request.SortBy?.Trim().ToLowerInvariant();
        var effectiveSortBy =
            (normalizedSortKey == "jobtitlesnapshot" && isJobTitleRestricted)
            || (normalizedSortKey == "departmentname" && isDeptRestricted)
                ? null
                : request.SortBy;

        var (items, totalCount) = await CrmContactNameSortingHelper.FetchContactsPageAsync(
            _contactRepository,
            _contactReadService,
            page,
            pageSize,
            visibilityPredicate,
            request.Search,
            primaryAccountId,
            matchedContactIds,
            effectiveSortBy,
            request.SortDirection,
            ct
        );

        var accountIds = items
            .Where(c => c.PrimaryAccountId.HasValue && c.PrimaryAccountId.Value != Guid.Empty)
            .Select(c => c.PrimaryAccountId!.Value)
            .Distinct()
            .ToList();

        var accountsById = new Dictionary<Guid, CrmAccountContactRef>();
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

        var personContactIds = items
            .Where(c => c.PersonContactId != Guid.Empty)
            .Select(c => c.PersonContactId)
            .Distinct()
            .ToList();

        var allContactIds = new HashSet<Guid>(personContactIds);
        foreach (var acc in accountsById.Values)
        {
            if (acc.CanonicalContactId != Guid.Empty)
            {
                allContactIds.Add(acc.CanonicalContactId);
            }
        }

        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> contactSummaries =
            new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>> contactPointsByContact =
            new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        try
        {
            contactSummaries = await CrmDisplayNameResolutionHelper.BatchResolveContactsAsync(
                _contactReadService,
                allContactIds,
                ct
            );
            if (!(isEmailRestricted && isPhoneRestricted) && personContactIds.Count > 0)
            {
                contactPointsByContact =
                    await CrmDisplayNameResolutionHelper.BatchResolveContactPointsAsync(
                        _contactReadService,
                        personContactIds,
                        ct
                    );
            }
        }
        catch
        {
            // Graceful fallback if Contacts service is unavailable
        }

        var dtos = new List<CrmContactDto>(items.Count);
        foreach (var contact in items)
        {
            contactSummaries.TryGetValue(contact.PersonContactId, out var personSummary);
            CrmContactMaskedSummaryDto? accountSummary = null;
            if (
                contact.PrimaryAccountId.HasValue
                && accountsById.TryGetValue(contact.PrimaryAccountId.Value, out var acc)
            )
            {
                contactSummaries.TryGetValue(acc.CanonicalContactId, out accountSummary);
            }

            string? email = null;
            string? phone = null;
            if (contactPointsByContact.TryGetValue(contact.PersonContactId, out var cps))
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
