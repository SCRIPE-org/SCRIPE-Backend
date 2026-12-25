using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Verifies that cross-entity CRM references belong strictly to the active tenant.
/// </summary>
public sealed class CrmTenantReferenceGuard : ICrmTenantReferenceGuard
{
    private readonly ICrmContactDirectoryReadService _partyReadService;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmTenantUserLookupReader _userLookupReader;
    private readonly ICrmTenantTeamLookupReader _teamLookupReader;

    public CrmTenantReferenceGuard(
        ICrmContactDirectoryReadService partyReadService,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmContactPartyRefRepository contactRepository,
        ICrmLeadRepository leadRepository,
        ICrmTenantUserLookupReader userLookupReader,
        ICrmTenantTeamLookupReader teamLookupReader
    )
    {
        _partyReadService = partyReadService;
        _accountRepository = accountRepository;
        _contactRepository = contactRepository;
        _leadRepository = leadRepository;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public Task<Result<Guid>> VerifyPartyAsync(
        Guid tenantId,
        Guid partyOrRefId,
        CancellationToken ct = default
    ) =>
        CrmReferenceValidationHelper.ResolveTenantPartyAsync(
            tenantId,
            partyOrRefId,
            _partyReadService,
            _accountRepository,
            _contactRepository,
            ct
        );

    public async Task<Error?> VerifyLeadAsync(
        Guid tenantId,
        Guid leadId,
        CancellationToken ct = default
    )
    {
        var lead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId)
        {
            return Error.Validation(
                "CRM_INVALID_LEAD_ID",
                "The specified lead was not found in the active workspace."
            );
        }

        return null;
    }

    public Task<Error?> VerifyActiveUserAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    ) =>
        CrmReferenceValidationHelper.ValidateActiveUserAsync(
            _userLookupReader,
            tenantId,
            userId,
            "CRM_INVALID_USER_ID",
            "The specified owner user does not belong to the active workspace or is inactive.",
            ct
        );

    public Task<Error?> VerifyActiveTeamAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    ) =>
        CrmReferenceValidationHelper.ValidateActiveTeamAsync(
            _teamLookupReader,
            tenantId,
            teamId,
            "CRM_INVALID_TEAM_ID",
            "The specified owner team does not belong to the active workspace or is inactive.",
            ct
        );
}
