using System.Linq.Expressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Handles <see cref="GetAccountByIdQuery"/> with D4 record visibility and FLS projection.
/// </summary>
public sealed class GetAccountByIdQueryHandler
    : IRequestHandler<GetAccountByIdQuery, Result<CrmAccount360Dto>>
{
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetAccountByIdQueryHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICrmContactPartyRefRepository contactRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        IRestrictedFieldsResolver restrictedFieldsResolver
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

    public async Task<Result<CrmAccount360Dto>> Handle(
        GetAccountByIdQuery request,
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
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.accounts.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.accounts.read."
            );
        }

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_ACCOUNT_INVALID_ID",
                "The provided account identifier is invalid."
            );
        }

        var account = await _accountRepository.GetByIdAsync(decryptedId.Value, ct);
        if (account == null || account.TenantId != tenantId.Value || account.IsDeleted)
        {
            return Error.NotFound(
                "CRM_ACCOUNT_NOT_FOUND",
                "The specified commercial account does not exist."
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

        if (
            !_visibilityPolicy.IsVisible(
                account,
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                activeGrants
            )
        )
        {
            return Error.Forbidden(
                "CRM_ACCOUNT_ACCESS_DENIED",
                "You do not have permission to view this account under record scoping rules."
            );
        }

        // 1. Resolve PartyKernel Organization details
        CrmPartyMaskedSummaryDto? partySummary = null;
        try
        {
            partySummary = await _partyReadService.GetPartySummaryAsync(account.PartyId, ct);
        }
        catch
        {
            // Graceful fallback
        }

        // 2. Resolve Linked Contacts (with D4 visibility + FLS masking + batch PartyKernel lookups)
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
        Expression<Func<CrmContactPartyRef, bool>> baseContactPred = c =>
            c.PrimaryAccountId == account.Id && c.TenantId == tenantId.Value && !c.IsDeleted;
        var combinedContactPred = CrmDisplayNameResolutionHelper.CombineAnd(
            baseContactPred,
            contactVisibilityPred
        );

        var (contactItems, _) = await _contactRepository.GetPagedAsync(
            1,
            100,
            combinedContactPred,
            ct: ct
        );

        var contactRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.contacts",
            ct
        );
        var isEmailRestricted = contactRestrictedFields.Contains(
            "email",
            StringComparer.OrdinalIgnoreCase
        );
        var isPhoneRestricted = contactRestrictedFields.Contains(
            "phone",
            StringComparer.OrdinalIgnoreCase
        );
        var isJobTitleRestricted =
            contactRestrictedFields.Contains(
                "jobTitleSnapshot",
                StringComparer.OrdinalIgnoreCase
            ) || contactRestrictedFields.Contains("jobTitle", StringComparer.OrdinalIgnoreCase);
        var isDeptRestricted =
            contactRestrictedFields.Contains(
                "departmentName",
                StringComparer.OrdinalIgnoreCase
            ) || contactRestrictedFields.Contains("department", StringComparer.OrdinalIgnoreCase);

        var personPartyIds = contactItems
            .Where(c => c.PersonPartyId != Guid.Empty)
            .Select(c => c.PersonPartyId)
            .Distinct()
            .ToList();

        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto> personSummaries =
            new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>> contactPointsByParty =
            new Dictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>();
        try
        {
            if (personPartyIds.Count > 0)
            {
                personSummaries = await CrmDisplayNameResolutionHelper.BatchResolvePartiesAsync(
                    _partyReadService,
                    personPartyIds,
                    ct
                );
                if (!(isEmailRestricted && isPhoneRestricted))
                {
                    contactPointsByParty =
                        await CrmDisplayNameResolutionHelper.BatchResolveContactPointsAsync(
                            _partyReadService,
                            personPartyIds,
                            ct
                        );
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        var contactsDtoList = new List<CrmAccountContactItemDto>(contactItems.Count);
        foreach (var c in contactItems)
        {
            personSummaries.TryGetValue(c.PersonPartyId, out var personSummary);
            string? email = null;
            string? phone = null;
            if (contactPointsByParty.TryGetValue(c.PersonPartyId, out var cps))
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

            contactsDtoList.Add(
                new CrmAccountContactItemDto(
                    Id: _idEncryption.Encrypt(c.Id),
                    PersonPartyId: _idEncryption.Encrypt(c.PersonPartyId),
                    FullNameEn: personSummary?.LegalNameEn ?? $"Contact #{c.Id.ToString()[..8]}",
                    FullNameAr: personSummary?.LegalNameAr,
                    JobTitle: isJobTitleRestricted ? null : c.JobTitleSnapshot,
                    Department: isDeptRestricted ? null : c.DepartmentName,
                    Email: email,
                    Phone: phone
                )
            );
        }

        // 3. Resolve Linked Opportunities (with D4 visibility + FLS masking)
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var isFinancialsRestricted = restrictedFields.Contains(
            "estimatedAmount",
            StringComparer.OrdinalIgnoreCase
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
        Expression<Func<CrmOpportunity, bool>> baseOppPred = o =>
            o.AccountId == account.Id && o.TenantId == tenantId.Value && !o.IsDeleted;
        var combinedOppPred = CrmDisplayNameResolutionHelper.CombineAnd(
            baseOppPred,
            oppVisibilityPred
        );

        var (oppItems, _) = await _opportunityRepository.GetPagedAsync(
            1,
            100,
            combinedOppPred,
            ct: ct
        );
        var oppsDtoList = new List<CrmAccountOpportunityItemDto>(oppItems.Count);
        foreach (var o in oppItems)
        {
            oppsDtoList.Add(
                new CrmAccountOpportunityItemDto(
                    Id: _idEncryption.Encrypt(o.Id),
                    Title: o.Title,
                    StageKey: o.StageKey,
                    StageLabelEn: o.StageLabelEnSnapshot,
                    StageLabelAr: o.StageLabelArSnapshot,
                    Status: o.Status.ToString(),
                    EstimatedAmount: isFinancialsRestricted ? null : o.EstimatedAmount,
                    CurrencyCode: o.CurrencyCode,
                    TargetCloseDate: o.TargetCloseDate.HasValue && o.TargetCloseDate.Value.Year > 1900
                        ? o.TargetCloseDate
                        : null
                )
            );
        }

        var dto = new CrmAccount360Dto(
            Id: _idEncryption.Encrypt(account.Id),
            PartyId: _idEncryption.Encrypt(account.PartyId),
            PartyTypeSnapshot: account.PartyTypeSnapshot,
            PartyLegalNameEn: partySummary?.LegalNameEn ?? $"Account #{account.Id.ToString()[..8]}",
            PartyLegalNameAr: partySummary?.LegalNameAr,
            CommercialTierCode: account.CommercialTierCode,
            PreferredCurrencyCode: account.PreferredCurrencyCode ?? "SAR",
            OwnerUserId: account.OwnerUserId.HasValue
                ? _idEncryption.Encrypt(account.OwnerUserId.Value)
                : null,
            OwnerTeamId: account.OwnerTeamId.HasValue
                ? _idEncryption.Encrypt(account.OwnerTeamId.Value)
                : null,
            CommercialNotes: account.CommercialNotes,
            RowVersion: account.RowVersion != null
                ? Convert.ToBase64String(account.RowVersion)
                : string.Empty,
            CreatedAt: account.CreatedAt,
            ModifiedAt: account.ModifiedAt,
            Contacts: contactsDtoList,
            Opportunities: oppsDtoList
        );

        return dto;
    }
}
