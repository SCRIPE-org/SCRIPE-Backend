using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Opportunities;

/// <summary>
/// Handles <see cref="GetOpportunitiesQuery"/> with tenant isolation, visibility policy, and field masking.
/// </summary>
public sealed class GetOpportunitiesQueryHandler
    : IRequestHandler<GetOpportunitiesQuery, Result<PagedResult<CrmOpportunityDto>>>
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

    public GetOpportunitiesQueryHandler(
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

    public async Task<Result<PagedResult<CrmOpportunityDto>>> Handle(
        GetOpportunitiesQuery request,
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

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );

        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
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
            request.OwnerTeamId,
            request.PipelineId
        );

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var isAmountRestricted =
            restrictedFields.Contains("estimatedAmount", StringComparer.OrdinalIgnoreCase)
            || restrictedFields.Contains("amount", StringComparer.OrdinalIgnoreCase);
        var effectiveSortBy =
            isAmountRestricted
            && string.Equals(
                request.SortBy?.Trim(),
                "estimatedAmount",
                StringComparison.OrdinalIgnoreCase
            )
                ? null
                : request.SortBy;

        var hasSortParams =
            !string.IsNullOrWhiteSpace(effectiveSortBy)
            || !string.IsNullOrWhiteSpace(request.SortDirection);

        var (items, totalCount) = hasSortParams
            ? await _opportunityRepository.GetPagedAsync(
                page,
                pageSize,
                visibilityPredicate,
                request.Search,
                request.Status,
                request.StageKey,
                request.CurrencyCode,
                effectiveSortBy,
                request.SortDirection,
                ct
            )
            : await _opportunityRepository.GetPagedAsync(
                page,
                pageSize,
                visibilityPredicate,
                request.Search,
                request.Status,
                request.StageKey,
                request.CurrencyCode,
                ct
            );
        var displayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForOpportunitiesAsync(
                tenantId.Value,
                items,
                _contactReadService,
                _accountRepository,
                _opportunityRepository,
                _userLookupReader,
                _teamLookupReader,
                ct
            );
        var dtos = items
            .Select(opp =>
                CrmOpportunityDtoMapper.MapToDto(
                    opp,
                    restrictedFields,
                    _idEncryption,
                    isReplay: false,
                    displayNames.GetValueOrDefault(opp.Id)
                )
            )
            .ToList();

        return new PagedResult<CrmOpportunityDto>(dtos, totalCount, page, pageSize);
    }
}
