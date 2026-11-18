using System.Linq.Expressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Contacts;

/// <summary>
/// Handles <see cref="GetContactByIdQuery"/> with visibility policy enforcement and linked opportunity resolution.
/// </summary>
public sealed class GetContactByIdQueryHandler
    : IRequestHandler<GetContactByIdQuery, Result<CrmContactContextDto>>
{
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public GetContactByIdQueryHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmContactContextDto>> Handle(
        GetContactByIdQuery request,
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
            && !_currentUser.HasPermission("crm.contacts.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.contacts.read."
            );
        }

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_CONTACT_INVALID_ID",
                "The provided contact identifier is invalid."
            );
        }

        var contact = await _contactRepository.GetByIdAsync(decryptedId.Value, ct);
        if (contact == null || contact.TenantId != tenantId.Value || contact.IsDeleted)
        {
            return Error.NotFound(
                "CRM_CONTACT_NOT_FOUND",
                "The specified commercial contact does not exist."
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
                contact,
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                activeGrants
            )
        )
        {
            return Error.Forbidden(
                "CRM_CONTACT_ACCESS_DENIED",
                "You do not have permission to view this contact under record scoping rules."
            );
        }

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
        var isNotesRestricted = contactRestrictedFields.Contains(
            "commercialNotes",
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

        CrmPartyMaskedSummaryDto? personSummary = null;
        string? email = null;
        string? phone = null;
        CrmPartyMaskedSummaryDto? accountSummary = null;

        try
        {
            personSummary = await _partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
            if (!(isEmailRestricted && isPhoneRestricted))
            {
                var contactPoints = await _partyReadService.GetPartyContactPointsAsync(
                    contact.PersonPartyId,
                    ct
                );
                if (!isEmailRestricted)
                {
                    email = contactPoints
                        .FirstOrDefault(cp =>
                            cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Value;
                }
                if (!isPhoneRestricted)
                {
                    phone = contactPoints
                        .FirstOrDefault(cp =>
                            cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase)
                        )
                        ?.Value;
                }
            }

            if (contact.PrimaryAccountId.HasValue)
            {
                var acc = await _accountRepository.GetByIdAsync(contact.PrimaryAccountId.Value, ct);
                if (acc != null && acc.TenantId == tenantId.Value && !acc.IsDeleted)
                {
                    accountSummary = await _partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        // Linked Opportunities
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
            o.TenantId == tenantId.Value
            && !o.IsDeleted
            && (
                (contact.PrimaryAccountId.HasValue && o.AccountId == contact.PrimaryAccountId.Value)
                || o.PartyId == contact.PersonPartyId
            );
        var combinedOppPred = CrmDisplayNameResolutionHelper.CombineAnd(
            baseOppPred,
            oppVisibilityPred
        );

        var (oppItems, _) = await _opportunityRepository.GetPagedAsync(
            1,
            50,
            combinedOppPred,
            ct: ct
        );

        var oppsList = new List<CrmContactOpportunityItemDto>(oppItems.Count);
        foreach (var o in oppItems)
        {
            oppsList.Add(
                new CrmContactOpportunityItemDto(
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

        var dto = new CrmContactContextDto(
            Id: _idEncryption.Encrypt(contact.Id),
            PersonPartyId: _idEncryption.Encrypt(contact.PersonPartyId),
            PrimaryAccountId: contact.PrimaryAccountId.HasValue
                ? _idEncryption.Encrypt(contact.PrimaryAccountId.Value)
                : null,
            PrimaryAccountNameEn: accountSummary?.LegalNameEn,
            PrimaryAccountNameAr: accountSummary?.LegalNameAr,
            PersonLegalNameEn: personSummary?.LegalNameEn
                ?? $"Contact #{contact.Id.ToString()[..8]}",
            PersonLegalNameAr: personSummary?.LegalNameAr,
            JobTitleSnapshot: isJobTitleRestricted ? null : contact.JobTitleSnapshot,
            DepartmentName: isDeptRestricted ? null : contact.DepartmentName,
            OwnerUserId: contact.OwnerUserId.HasValue
                ? _idEncryption.Encrypt(contact.OwnerUserId.Value)
                : null,
            OwnerTeamId: contact.OwnerTeamId.HasValue
                ? _idEncryption.Encrypt(contact.OwnerTeamId.Value)
                : null,
            CommercialNotes: isNotesRestricted ? null : contact.CommercialNotes,
            Email: email,
            Phone: phone,
            RowVersion: contact.RowVersion != null
                ? Convert.ToBase64String(contact.RowVersion)
                : string.Empty,
            CreatedAt: contact.CreatedAt,
            ModifiedAt: contact.ModifiedAt,
            Opportunities: oppsList
        );

        return dto;
    }
}
