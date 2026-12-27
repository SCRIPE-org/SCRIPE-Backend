using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Handler for <see cref="GetDealContactRolesQuery"/> enforcing tenant and D4/B record visibility on the parent opportunity.
/// </summary>
public sealed class GetDealContactRolesQueryHandler
    : IRequestHandler<GetDealContactRolesQuery, Result<IReadOnlyList<CrmDealContactRoleDto>>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;
    private readonly ICrmPersonContactRefRepository? _contactRepository;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetDealContactRolesQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? contactReadService = null,
        ICrmPersonContactRefRepository? contactRepository = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _contactReadService = contactReadService;
        _contactRepository = contactRepository;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<CrmDealContactRoleDto>>> Handle(
        GetDealContactRolesQuery request,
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

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.opportunities.read")
            && !_currentUser.HasPermission("crm.opportunities.update")
        )
        {
            return Error.Forbidden(
                "Forbidden",
                "You do not have permission to read deal buying committee contacts."
            );
        }

        if (!TryResolveGuid(request.OpportunityId, out var oppId))
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunity = await _opportunityRepository.GetByIdAsync(oppId, ct);
        if (opportunity is null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (
            _currentUser.Id.HasValue
            && _currentUser.Id.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedUser
        )
        {
            var canView = await _visibilityPolicy.CanViewRecordAsync(
                opportunity,
                tenantId.Value,
                _currentUser.Id.Value,
                request.CallerTeamIds ?? Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            );
            if (!canView)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }
        }

        var roles = await _opportunityRepository.GetContactRolesAsync(oppId, ct);
        var canonicalContactIds = roles
            .Where(r => r.CanonicalContactId != Guid.Empty)
            .Select(r => r.CanonicalContactId)
            .Distinct()
            .ToList();

        var contactSummaries =
            canonicalContactIds.Count > 0
                ? await CRM.Application.Common.CrmDisplayNameResolutionHelper.BatchResolveContactsAsync(
                    _contactReadService,
                    canonicalContactIds,
                    ct
                )
                : new Dictionary<
                    Guid,
                    Core.Application.Abstractions.Crm.CrmContactMaskedSummaryDto
                >();

        var restrictedContactFields =
            _restrictedFieldsResolver != null
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.contacts", ct)
                    ?? new HashSet<string>()
                : new HashSet<string>();
        var emailMasked = restrictedContactFields.Any(f =>
            string.Equals(f, "email", StringComparison.OrdinalIgnoreCase)
        );

        var jobTitleByContact = new Dictionary<Guid, string?>();
        if (_contactRepository != null && canonicalContactIds.Count > 0)
        {
            var contactsByContact = await _contactRepository.GetByPersonContactIdsAsync(
                canonicalContactIds.Take(50).ToList(),
                ct
            );
            foreach (var (pid, contact) in contactsByContact)
            {
                if (contact.TenantId == tenantId.Value && !contact.IsDeleted)
                {
                    jobTitleByContact[pid] = contact.JobTitleSnapshot;
                }
            }
        }

        IReadOnlyList<CrmDealContactRoleDto> dtos = roles
            .Select(role =>
            {
                contactSummaries.TryGetValue(role.CanonicalContactId, out var summary);
                jobTitleByContact.TryGetValue(role.CanonicalContactId, out var jobTitle);
                return new CrmDealContactRoleDto(
                    Id: _idEncryption.Encrypt(role.Id),
                    OpportunityId: _idEncryption.Encrypt(role.OpportunityId),
                    CanonicalContactId: _idEncryption.Encrypt(role.CanonicalContactId),
                    StakeholderRole: role.StakeholderRole,
                    IsPrimary: role.IsPrimary,
                    Notes: role.Notes,
                    CreatedAt: role.CreatedAt,
                    ContactDisplayName: summary?.LegalNameEn,
                    Email: emailMasked ? null : summary?.PrimaryEmail,
                    JobTitle: jobTitle
                );
            })
            .ToList();

        return Result<IReadOnlyList<CrmDealContactRoleDto>>.Success(dtos);
    }

    private bool TryResolveGuid(string encryptedOrRaw, out Guid guid)
    {
        var dec = _idEncryption.TryDecrypt(encryptedOrRaw);
        if (dec.HasValue && dec.Value != Guid.Empty)
        {
            guid = dec.Value;
            return true;
        }
        guid = Guid.Empty;
        return false;
    }
}
