using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Reports;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Reports;

/// <summary>
/// Handler for GetPipelineReportQuery enforcing tenant isolation, D4/B record visibility before aggregation,
/// FLS monetary masking, and currency-grouped totals (SCRIPE-745).
/// </summary>
public sealed partial class GetPipelineReportQueryHandler
    : IRequestHandler<GetPipelineReportQuery, Result<PipelineReportDto>>
{
    private const int MaxReportPageSize = 100;
    private const int MaxSafetyPages = 100;

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly ICurrencyExchangeService? _currencyExchangeService;

    public GetPipelineReportQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmLeadRepository leadRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmSalesActivityRepository? activityRepository = null,
        ICurrencyExchangeService? currencyExchangeService = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _activityRepository = activityRepository;
        _currencyExchangeService = currencyExchangeService;
    }

    public async Task<Result<PipelineReportDto>> Handle(
        GetPipelineReportQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.reports.read"))
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.reports.read."
            );

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();
        var utcNow = DateTime.UtcNow;

        var pipeline = await _pipelineRepository.GetDefaultPipelineAsync(ct)
            ?? await _pipelineRepository.GetActivePipelineAsync("deal", ct)
            ?? GetDefaultPipelineQueryHandler.BuildTransientDefaultPipeline(tenantId.Value);
        var orderedStages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var proposalSortOrder = orderedStages
            .FirstOrDefault(s => s.StageKey == DefaultStageKeys.Proposal)
            ?.SortOrder
            ?? 4;

        var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            utcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );
        var oppPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            oppGrants
        );

        var oppRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var isAmountMasked = oppRestrictedFields.Contains(
            "estimatedAmount",
            StringComparer.OrdinalIgnoreCase
        );

        var oppAggregate = await _opportunityRepository.GetScopedReportAggregateAsync(
            oppPredicate,
            ct
        );
        IReadOnlyList<CrmOpportunity>? visibleOpportunities = null;
        IReadOnlyList<CurrencyPipelineBreakdownDto> currencyBreakdowns;

        if (oppAggregate is not null)
        {
            currencyBreakdowns =
                await PipelineReportMetricsCalculator.BuildCurrencyBreakdownsFromBucketsAsync(
                    oppAggregate.StageBuckets,
                    orderedStages,
                    proposalSortOrder,
                    isAmountMasked,
                    request.CurrencyCode,
                    _currencyExchangeService
                );
        }
        else
        {
            var pagedOpps = new List<CrmOpportunity>();
            for (var page = 1; page <= MaxSafetyPages; page++)
            {
                var (pageItems, totalCount) = await _opportunityRepository.GetPagedAsync(
                    page,
                    MaxReportPageSize,
                    oppPredicate,
                    null,
                    null,
                    null,
                    null,
                    ct
                );
                if (pageItems.Count == 0)
                    break;

                pagedOpps.AddRange(pageItems);
                if (pagedOpps.Count >= totalCount || pageItems.Count < MaxReportPageSize)
                    break;
            }

            visibleOpportunities = pagedOpps;
            currencyBreakdowns = await PipelineReportMetricsCalculator.BuildCurrencyBreakdownsAsync(
                pagedOpps,
                orderedStages,
                proposalSortOrder,
                isAmountMasked,
                request.CurrencyCode,
                _currencyExchangeService
            );
        }

        return await BuildFullReportAsync(
            pipeline,
            isAmountMasked,
            currencyBreakdowns,
            oppAggregate,
            visibleOpportunities,
            oppPredicate,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            utcNow,
            ct
        );
    }
}
