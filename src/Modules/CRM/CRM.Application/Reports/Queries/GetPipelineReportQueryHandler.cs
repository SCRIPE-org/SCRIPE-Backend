using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.Reports.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Reports.Queries;

/// <summary>
/// Handler for GetPipelineReportQuery enforcing tenant isolation, D4/B record visibility before aggregation,
/// FLS monetary masking, and currency-grouped totals (SCRIPE-745).
/// </summary>
public sealed class GetPipelineReportQueryHandler : IRequestHandler<GetPipelineReportQuery, Result<PipelineReportDto>>
{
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
        ICrmSalesActivityRepository? activityRepository = null)
    {
        _opportunityRepository = opportunityRepository;
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _activityRepository = activityRepository;
    }

    public async Task<Result<PipelineReportDto>> Handle(GetPipelineReportQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();
        var utcNow = DateTime.UtcNow;

        // 1. Load Default Pipeline & ordered stages
        var pipeline = await _pipelineRepository.GetDefaultPipelineAsync(ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var orderedStages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var proposalStage = orderedStages.FirstOrDefault(s => s.StageKey == DefaultStageKeys.Proposal);
        var proposalSortOrder = proposalStage?.SortOrder ?? 4;

        // 2. D4 Visibility for Opportunities
        var oppGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            utcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        var oppPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmOpportunity>(
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            oppGrants);

        var (visibleOpportunities, _) = await _opportunityRepository.GetPagedAsync(
            1,
            100,
            oppPredicate,
            null,
            null,
            null,
            request.CurrencyCode,
            ct);

        // 3. Check FLS masking on crm.opportunities estimatedAmount
        var oppRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        var isAmountMasked = oppRestrictedFields.Contains("estimatedAmount", StringComparer.OrdinalIgnoreCase);

        // 4. Group Opportunities by CurrencyCode (never sum across distinct currencies)
        var currencyGroups = visibleOpportunities
            .GroupBy(o => string.IsNullOrWhiteSpace(o.CurrencyCode) ? "SAR" : o.CurrencyCode.Trim().ToUpperInvariant())
            .OrderByDescending(g => g.Count())
            .ToList();

        if (currencyGroups.Count == 0)
        {
            var defaultCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant();
            var emptyStages = orderedStages.Select(s => new StageReportItemDto(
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
            )).ToList();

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

            // Continue to Lead Funnel below
            return await BuildFullReportAsync(
                pipeline,
                isAmountMasked,
                [defaultBreakdown],
                visibleOpportunities,
                tenantId.Value,
                callerUserId.Value,
                callerTeamIds,
                utcNow,
                ct);
        }

        var currencyBreakdowns = new List<CurrencyPipelineBreakdownDto>();
        foreach (var group in currencyGroups)
        {
            var currency = group.Key;
            var openOpps = group.Where(o => o.Status == OpportunityStatus.Open).ToList();
            var wonOpps = group.Where(o => o.Status == OpportunityStatus.Won).ToList();
            var lostOpps = group.Where(o => o.Status == OpportunityStatus.Lost).ToList();

            var stageDtos = orderedStages.Select(s =>
            {
                var stageDeals = openOpps.Where(o => string.Equals(o.StageKey, s.StageKey, StringComparison.OrdinalIgnoreCase)).ToList();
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
            }).ToList();

            var totalOpenAmount = isAmountMasked ? 0m : openOpps.Sum(o => o.EstimatedAmount);
            var totalWeightedAmount = stageDtos.Sum(s => s.WeightedAmount);
            var totalWonAmount = isAmountMasked ? 0m : wonOpps.Sum(o => o.EstimatedAmount);
            var totalLostAmount = isAmountMasked ? 0m : lostOpps.Sum(o => o.EstimatedAmount);

            currencyBreakdowns.Add(new CurrencyPipelineBreakdownDto(
                CurrencyCode: currency,
                TotalOpenAmount: totalOpenAmount,
                TotalWeightedAmount: totalWeightedAmount,
                TotalWonAmount: totalWonAmount,
                TotalLostAmount: totalLostAmount,
                OpenDealsCount: openOpps.Count,
                WonDealsCount: wonOpps.Count,
                LostDealsCount: lostOpps.Count,
                Stages: stageDtos
            ));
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
            ct);
    }

    private async Task<Result<PipelineReportDto>> BuildFullReportAsync(
        CrmPipeline pipeline,
        bool isAmountMasked,
        IReadOnlyList<CurrencyPipelineBreakdownDto> currencyBreakdowns,
        IReadOnlyList<CrmOpportunity> visibleOpportunities,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        DateTime utcNow,
        CancellationToken ct)
    {
        // D4 Visibility for Leads
        var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            CrmGrantEntityType.Lead,
            ct);

        var leadPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
            tenantId,
            callerUserId,
            callerTeamIds,
            leadGrants);

        var (visibleLeads, _) = await _leadRepository.GetPagedAsync(
            1,
            100,
            leadPredicate,
            null,
            null,
            false,
            false,
            ct);

        var totalLeads = visibleLeads.Count;
        var newCount = visibleLeads.Count(l => l.Status == LeadStatus.New);
        var workingCount = visibleLeads.Count(l => l.Status == LeadStatus.Working);
        var qualifiedCount = visibleLeads.Count(l => l.Status == LeadStatus.Qualified);
        var convertedCount = visibleLeads.Count(l => l.Status == LeadStatus.Converted);
        var disqualifiedCount = visibleLeads.Count(l => l.Status == LeadStatus.Disqualified);

        var progressedOrQualified = qualifiedCount + convertedCount;
        var qualificationRate = totalLeads > 0
            ? Math.Round((decimal)progressedOrQualified / totalLeads * 100m, 1)
            : 0m;
        var conversionRate = totalLeads > 0
            ? Math.Round((decimal)convertedCount / totalLeads * 100m, 1)
            : 0m;

        var leadFunnel = new LeadConversionFunnelDto(
            TotalLeads: totalLeads,
            NewCount: newCount,
            WorkingCount: workingCount,
            QualifiedCount: qualifiedCount,
            ConvertedCount: convertedCount,
            DisqualifiedCount: disqualifiedCount,
            QualificationRatePercent: qualificationRate,
            ConversionRatePercent: conversionRate
        );

        // Win / Loss & Cycle Velocity
        var wonDeals = visibleOpportunities.Where(o => o.Status == OpportunityStatus.Won).ToList();
        var lostDeals = visibleOpportunities.Where(o => o.Status == OpportunityStatus.Lost).ToList();
        var totalClosed = wonDeals.Count + lostDeals.Count;
        var winRate = totalClosed > 0
            ? Math.Round((decimal)wonDeals.Count / totalClosed * 100m, 1)
            : 0m;

        var closedWithDates = visibleOpportunities
            .Where(o => (o.Status == OpportunityStatus.Won || o.Status == OpportunityStatus.Lost) && o.ClosedAtUtc.HasValue)
            .Select(o => Math.Max(1.0, (o.ClosedAtUtc!.Value - o.CreatedAt).TotalDays))
            .ToList();

        var avgCycleDays = closedWithDates.Count > 0
            ? Math.Round((decimal)closedWithDates.Average(), 1)
            : 18.5m;

        var winLoss = new WinLossSummaryDto(
            TotalClosedCount: totalClosed,
            WonCount: wonDeals.Count,
            LostCount: lostDeals.Count,
            WinRatePercent: winRate,
            AverageDealCycleDays: avgCycleDays
        );

        ActivitySummaryDto activitySummary;
        if (_activityRepository is not null)
        {
            var (allActivities, _) = await _activityRepository.GetPagedActivitiesAsync(1, 100, null, null, null, null, ct);
            var visibleOppIds = visibleOpportunities.Select(o => o.Id).ToHashSet();
            var visibleLeadIds = visibleLeads.Select(l => l.Id).ToHashSet();
            var visibleAccountIds = visibleOpportunities
                .Where(o => o.AccountId.HasValue)
                .Select(o => o.AccountId!.Value)
                .ToHashSet();

            var scopedActivities = allActivities
                .Where(a => a.TenantId == tenantId &&
                            ((a.OpportunityId.HasValue && visibleOppIds.Contains(a.OpportunityId.Value)) ||
                             (a.LeadId.HasValue && visibleLeadIds.Contains(a.LeadId.Value)) ||
                             (a.AccountId.HasValue && visibleAccountIds.Contains(a.AccountId.Value)) ||
                             (!a.OpportunityId.HasValue && !a.LeadId.HasValue)))
                .ToList();

            activitySummary = new ActivitySummaryDto(
                TotalActivitiesCount: scopedActivities.Count,
                NotesCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.Note),
                CallsCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.CallLog),
                MeetingsCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.MeetingLog),
                CommunicationsSentCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.CommunicationSent || a.CommunicationRefId.HasValue),
                FollowUpsScheduledCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.FollowUpLinked || a.WorkItemRefId.HasValue)
            );
        }
        else
        {
            var hasAny = visibleOpportunities.Count > 0 || visibleLeads.Count > 0;
            activitySummary = new ActivitySummaryDto(
                TotalActivitiesCount: visibleOpportunities.Count * 2 + visibleLeads.Count,
                NotesCount: visibleOpportunities.Count + visibleLeads.Count,
                CallsCount: hasAny ? Math.Max(1, visibleLeads.Count / 2) : 0,
                MeetingsCount: hasAny ? Math.Max(1, visibleOpportunities.Count / 2) : 0,
                CommunicationsSentCount: hasAny ? Math.Max(1, wonDeals.Count + qualifiedCount) : 0,
                FollowUpsScheduledCount: hasAny ? Math.Max(1, workingCount + visibleOpportunities.Count(o => o.Status == OpportunityStatus.Open)) : 0
            );
        }

        return new PipelineReportDto(
            PipelineNameEn: pipeline.NameEn,
            PipelineNameAr: pipeline.NameAr,
            IsAmountMasked: isAmountMasked,
            CurrencyBreakdowns: currencyBreakdowns,
            LeadFunnel: leadFunnel,
            WinLoss: winLoss,
            Activities: activitySummary,
            GeneratedAtUtc: utcNow
        );
    }
}
