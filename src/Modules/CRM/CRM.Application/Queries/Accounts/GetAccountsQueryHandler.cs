using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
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

        var (items, totalCount) = await _accountRepository.GetPagedAsync(
            page,
            pageSize,
            visibilityPredicate,
            request.Search,
            request.TierCode,
            ct
        );

        var dtos = new List<CrmAccountDto>(items.Count);
        foreach (var account in items)
        {
            CrmPartyMaskedSummaryDto? partySummary = null;
            try
            {
                partySummary = await _partyReadService.GetPartySummaryAsync(account.PartyId, ct);
            }
            catch
            {
                // Graceful fallback if PartyKernel service is unavailable
            }

            // Optional counts (safely handled)
            var (contacts, contactCount) = await _contactRepository.GetPagedAsync(
                1,
                1,
                c => c.PrimaryAccountId == account.Id,
                ct: ct
            );
            var (opps, oppCount) = await _opportunityRepository.GetPagedAsync(
                1,
                1,
                o => o.AccountId == account.Id,
                ct: ct
            );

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
