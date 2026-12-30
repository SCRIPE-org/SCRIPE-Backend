using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Leads;

/// <summary>
/// Handler for GetLeadsQuery enforcing D4/B Row-Level Security, FLS masking, and search filtering.
/// </summary>
public sealed class GetLeadsQueryHandler
    : IRequestHandler<GetLeadsQuery, Result<PagedResult<CrmLeadDto>>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;
    private readonly ICrmAccountContactRefRepository? _accountRepository;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _userLookupReader;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? _teamLookupReader;

    public GetLeadsQueryHandler(
        ICrmLeadRepository leadRepository,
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
        _leadRepository = leadRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactReadService = contactReadService;
        _accountRepository = accountRepository;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<PagedResult<CrmLeadDto>>> Handle(
        GetLeadsQuery request,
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

        if (!_currentUser.IsSystemProtectedUser && !_currentUser.HasPermission("crm.leads.read"))
        {
            return Error.Forbidden("Forbidden", "You do not have permission to read leads.");
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        // Resolve D4/B Manager Grants for Leads
        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        // Build SQL-composable predicate
        var visibilityPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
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

        // Resolve FLS for search matching
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var includeEmailInSearch =
            !restrictedFields.Contains("email", StringComparer.OrdinalIgnoreCase)
            && !restrictedFields.Contains("submissionEmail", StringComparer.OrdinalIgnoreCase);
        var includePhoneInSearch =
            !restrictedFields.Contains("phone", StringComparer.OrdinalIgnoreCase)
            && !restrictedFields.Contains("submissionPhone", StringComparer.OrdinalIgnoreCase);

        var isEstimatedValueRestricted = restrictedFields.Contains(
            "estimatedValue",
            StringComparer.OrdinalIgnoreCase
        );
        var effectiveSortBy =
            isEstimatedValueRestricted
            && string.Equals(
                request.SortBy?.Trim(),
                "estimatedValue",
                StringComparison.OrdinalIgnoreCase
            )
                ? null
                : request.SortBy;

        var hasSortParams =
            !string.IsNullOrWhiteSpace(effectiveSortBy)
            || !string.IsNullOrWhiteSpace(request.SortDirection);

        var (items, totalCount) = hasSortParams
            ? await _leadRepository.GetPagedAsync(
                page,
                pageSize,
                visibilityPredicate,
                request.Search,
                request.Status,
                includeEmailInSearch,
                includePhoneInSearch,
                effectiveSortBy,
                request.SortDirection,
                ct
            )
            : await _leadRepository.GetPagedAsync(
                page,
                pageSize,
                visibilityPredicate,
                request.Search,
                request.Status,
                includeEmailInSearch,
                includePhoneInSearch,
                ct
            );

        var displayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForLeadsAsync(
                tenantId.Value,
                items,
                _contactReadService,
                _accountRepository,
                _userLookupReader,
                _teamLookupReader,
                ct
            );

        var dtos = items
            .Select(lead =>
                CrmLeadDtoMapper.MapToDto(
                    lead,
                    restrictedFields,
                    _idEncryption,
                    isReplay: false,
                    displayNames.GetValueOrDefault(lead.Id)
                )
            )
            .ToList();

        return new PagedResult<CrmLeadDto>(dtos, totalCount, page, pageSize);
    }
}
