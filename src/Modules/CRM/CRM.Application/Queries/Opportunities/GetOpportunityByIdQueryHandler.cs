using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Handles <see cref="GetOpportunityByIdQuery"/> with visibility policy enforcement and stage history hydration.
/// </summary>
public sealed class GetOpportunityByIdQueryHandler
    : IRequestHandler<GetOpportunityByIdQuery, Result<OpportunityDetailDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;
    private readonly ICrmAccountContactRefRepository? _accountRepository;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _userLookupReader;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? _teamLookupReader;

    public GetOpportunityByIdQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? contactReadService = null,
        ICrmAccountContactRefRepository? accountRepository = null,
        Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? userLookupReader = null,
        Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? teamLookupReader = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactReadService = contactReadService;
        _accountRepository = accountRepository;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<OpportunityDetailDto>> Handle(
        GetOpportunityByIdQuery request,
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
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.opportunities.read")
        )
        {
            return Error.Forbidden(
                "Forbidden",
                "You do not have permission to read opportunities."
            );
        }

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunity = await _opportunityRepository.GetByIdAsync(decryptedId.Value, ct);
        if (opportunity == null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            request.CallerTeamIds ?? Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canView)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var displayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForOpportunitiesAsync(
                tenantId.Value,
                [opportunity],
                _contactReadService,
                _accountRepository,
                _opportunityRepository,
                _userLookupReader,
                _teamLookupReader,
                ct
            );
        var opportunityDto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            displayNames.GetValueOrDefault(opportunity.Id)
        );

        var historyEntities = await _opportunityRepository.GetStageHistoryAsync(opportunity.Id, ct);
        var historyDtos = historyEntities
            .OrderByDescending(h => h.OccurredAtUtc)
            .Select(h => CrmOpportunityDtoMapper.MapStageHistory(h, _idEncryption))
            .ToList();

        return new OpportunityDetailDto(opportunityDto, historyDtos);
    }
}
