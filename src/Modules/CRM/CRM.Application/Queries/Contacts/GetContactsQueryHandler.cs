using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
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
    private readonly ICrmPartyReadService _partyReadService;

    public GetContactsQueryHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService
    )
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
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

        Guid? primaryAccountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            primaryAccountId = _idEncryption.TryDecrypt(request.AccountId);
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmContactPartyRef>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            activeGrants
        );

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _contactRepository.GetPagedAsync(
            page,
            pageSize,
            visibilityPredicate,
            request.Search,
            primaryAccountId,
            ct
        );

        var dtos = new List<CrmContactDto>(items.Count);
        foreach (var contact in items)
        {
            CrmPartyMaskedSummaryDto? personSummary = null;
            CrmPartyMaskedSummaryDto? accountSummary = null;
            string? email = null;
            string? phone = null;

            try
            {
                personSummary = await _partyReadService.GetPartySummaryAsync(
                    contact.PersonPartyId,
                    ct
                );
                var contactPoints = await _partyReadService.GetPartyContactPointsAsync(
                    contact.PersonPartyId,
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

                if (contact.PrimaryAccountId.HasValue)
                {
                    var acc = await _accountRepository.GetByIdAsync(
                        contact.PrimaryAccountId.Value,
                        ct
                    );
                    if (acc != null)
                    {
                        accountSummary = await _partyReadService.GetPartySummaryAsync(
                            acc.PartyId,
                            ct
                        );
                    }
                }
            }
            catch
            {
                // Graceful fallback
            }

            dtos.Add(
                CrmContactDtoMapper.MapToDto(
                    contact,
                    _idEncryption,
                    personSummary,
                    accountSummary,
                    email,
                    phone
                )
            );
        }

        return new PagedResult<CrmContactDto>(dtos, totalCount, page, pageSize);
    }
}
