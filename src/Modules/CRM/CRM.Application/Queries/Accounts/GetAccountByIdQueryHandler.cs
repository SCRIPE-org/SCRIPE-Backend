using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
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

        // 2. Resolve Linked Contacts
        var (contactItems, _) = await _contactRepository.GetPagedAsync(
            1,
            100,
            c => c.PrimaryAccountId == account.Id,
            ct: ct
        );
        var contactsDtoList = new List<CrmAccountContactItemDto>(contactItems.Count);
        foreach (var c in contactItems)
        {
            CrmPartyMaskedSummaryDto? personSummary = null;
            string? email = null;
            string? phone = null;
            try
            {
                personSummary = await _partyReadService.GetPartySummaryAsync(c.PersonPartyId, ct);
                var contactPoints = await _partyReadService.GetPartyContactPointsAsync(
                    c.PersonPartyId,
                    ct
                );
                email = contactPoints
                    .FirstOrDefault(cp =>
                        cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase)
                    )
                    ?.Value;
                phone = contactPoints
                    .FirstOrDefault(cp =>
                        cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase)
                    )
                    ?.Value;
            }
            catch
            {
                // Graceful fallback
            }

            contactsDtoList.Add(
                new CrmAccountContactItemDto(
                    Id: _idEncryption.Encrypt(c.Id),
                    PersonPartyId: _idEncryption.Encrypt(c.PersonPartyId),
                    FullNameEn: personSummary?.LegalNameEn ?? $"Contact #{c.Id.ToString()[..8]}",
                    FullNameAr: personSummary?.LegalNameAr,
                    JobTitle: c.JobTitleSnapshot,
                    Department: c.DepartmentName,
                    Email: email,
                    Phone: phone
                )
            );
        }

        // 3. Resolve Linked Opportunities
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var isFinancialsRestricted = restrictedFields.Contains(
            "estimatedAmount",
            StringComparer.OrdinalIgnoreCase
        );

        var (oppItems, _) = await _opportunityRepository.GetPagedAsync(
            1,
            100,
            o => o.AccountId == account.Id,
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
                    TargetCloseDate: o.TargetCloseDate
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
