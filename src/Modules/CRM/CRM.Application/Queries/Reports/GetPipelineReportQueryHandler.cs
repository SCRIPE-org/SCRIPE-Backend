using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Reports;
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

    public GetPipelineReportQueryHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmLeadRepository leadRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmSalesActivityRepository? activityRepository = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _activityRepository = activityRepository;
    }

    public async Task<Result<PipelineReportDto>> Handle(
        GetPipelineReportQuery request,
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
        var utcNow = DateTime.UtcNow;

        // 1. Load Default Pipeline & ordered stages
        var pipeline =
            await _pipelineRepository.GetDefaultPipelineAsync(ct)
            ?? await _pipelineRepository.GetActivePipelineAsync("deal", ct)
            ?? CRM.Application.Queries.Pipelines.GetDefaultPipelineQueryHandler.BuildTransientDefaultPipeline(
                tenantId.Value
            );
        var orderedStages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var proposalStage = orderedStages.FirstOrDefault(s =>
            s.StageKey == DefaultStageKeys.Proposal
        );
        var proposalSortOrder = proposalStage?.SortOrder ?? 4;

        // 2. D4 Visibility for Opportunities (AsNoTracking + bounded pagination in chunks of MaxReportPageSize <= 100)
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

        var visibleOpportunities = new List<CrmOpportunity>();
        for (var page = 1; page <= MaxSafetyPages; page++)
        {
            var (pageItems, totalCount) = await _opportunityRepository.GetPagedAsync(
                page,
                MaxReportPageSize,
                oppPredicate,
                null,
                null,
                null,
                request.CurrencyCode,
                ct
            );

            if (pageItems.Count == 0)
            {
                break;
            }

            visibleOpportunities.AddRange(pageItems);
            if (visibleOpportunities.Count >= totalCount || pageItems.Count < MaxReportPageSize)
            {
                break;
            }
        }

        // 3. Check FLS masking on crm.opportunities estimatedAmount
        var oppRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var isAmountMasked = oppRestrictedFields.Contains(
            "estimatedAmount",
            StringComparer.OrdinalIgnoreCase
        );

        // 4. Project to lightweight scalar records and group by CurrencyCode (never sum across distinct currencies)
        var projectedOpportunities = visibleOpportunities
            .Select(o => new
            {
                Currency = string.IsNullOrWhiteSpace(o.CurrencyCode)
                    ? "SAR"
                    : o.CurrencyCode.Trim().ToUpperInvariant(),
                o.Status,
                o.StageKey,
                o.EstimatedAmount,
            })
            .ToList();

        var currencyGroups = projectedOpportunities
            .GroupBy(o => o.Currency)
            .OrderByDescending(g => g.Count())
            .ToList();

        if (currencyGroups.Count == 0)
        {
            var defaultCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant();
            var emptyStages = orderedStages
                .Select(s => new StageReportItemDto(
                    StageKey: s.StageKey,
                    LabelEn: s.LabelEn,
                    LabelAr: s.LabelAr,
                    SortOrder: s.SortOrder,
                    WinProbabilityPercent: s.ProbabilityPercent,
                    RequiresVerifiedParty: s.RequiresVerifiedParty(proposalSortOrder),
                    DealCount: 0,
                    TotalAmount: 0m,
                    WeightedAmount: 0m,
                    CurrencyCode: defaultCode
                ))
                .ToList();

            var defaultBreakdown = new CurrencyPipelineBreakdownDto(
                CurrencyCode: defaultCode,
                TotalOpenAmount: 0m,
                TotalWeightedAmount: 0m,
                TotalWonAmount: 0m,
                TotalLostAmount: 0m,
                OpenDealsCount: 0,
                WonDealsCount: 0,
                LostDealsCount: 0,
                Stages: emptyStages
            );

            return await BuildFullReportAsync(
                pipeline,
                isAmountMasked,
                [defaultBreakdown],
                visibleOpportunities,
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                utcNow,
                ct
            );
        }

        var currencyBreakdowns = new List<CurrencyPipelineBreakdownDto>();
        foreach (var group in currencyGroups)
        {
            var currency = group.Key;
            var openOpps = group.Where(o => o.Status == OpportunityStatus.Open).ToList();
            var wonOpps = group.Where(o => o.Status == OpportunityStatus.Won).ToList();
            var lostOpps = group.Where(o => o.Status == OpportunityStatus.Lost).ToList();

            var stageDtos = orderedStages
                .Select(s =>
                {
                    var stageDeals = openOpps
                        .Where(o =>
                            string.Equals(
                                o.StageKey,
                                s.StageKey,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        .ToList();
                    var rawTotal = isAmountMasked ? 0m : stageDeals.Sum(o => o.EstimatedAmount);
                    var probFactor = (s.ProbabilityPercent ?? 0m) / 100m;
                    var weighted = Math.Round(rawTotal * probFactor, 2);

                    return new StageReportItemDto(
                        StageKey: s.StageKey,
                        LabelEn: s.LabelEn,
                        LabelAr: s.LabelAr,
                        SortOrder: s.SortOrder,
                        WinProbabilityPercent: s.ProbabilityPercent,
                        RequiresVerifiedParty: s.RequiresVerifiedParty(proposalSortOrder),
                        DealCount: stageDeals.Count,
                        TotalAmount: rawTotal,
                        WeightedAmount: weighted,
                        CurrencyCode: currency
                    );
                })
                .ToList();

            var totalOpenAmount = isAmountMasked ? 0m : openOpps.Sum(o => o.EstimatedAmount);
            var totalWeightedAmount = stageDtos.Sum(s => s.WeightedAmount);
            var totalWonAmount = isAmountMasked ? 0m : wonOpps.Sum(o => o.EstimatedAmount);
            var totalLostAmount = isAmountMasked ? 0m : lostOpps.Sum(o => o.EstimatedAmount);

            currencyBreakdowns.Add(
                new CurrencyPipelineBreakdownDto(
                    CurrencyCode: currency,
                    TotalOpenAmount: totalOpenAmount,
                    TotalWeightedAmount: totalWeightedAmount,
                    TotalWonAmount: totalWonAmount,
                    TotalLostAmount: totalLostAmount,
                    OpenDealsCount: openOpps.Count,
                    WonDealsCount: wonOpps.Count,
                    LostDealsCount: lostOpps.Count,
                    Stages: stageDtos
                )
            );
        }

        return await BuildFullReportAsync(
            pipeline,
            isAmountMasked,
            currencyBreakdowns,
            visibleOpportunities,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            utcNow,
            ct
        );
    }
}
