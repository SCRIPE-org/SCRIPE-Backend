using System.Linq.Expressions;
using Core.Application.Common;
using CRM.Application.DTOs.Reports;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Reports;

/// <summary>
/// Lead conversion funnel, win/loss velocity, and activity summary builders for <see cref="GetPipelineReportQueryHandler"/>.
/// </summary>
public sealed partial class GetPipelineReportQueryHandler
{
    private async Task<Result<PipelineReportDto>> BuildFullReportAsync(
        CrmPipeline pipeline,
        bool isAmountMasked,
        IReadOnlyList<CurrencyPipelineBreakdownDto> currencyBreakdowns,
        CrmOpportunityReportAggregate? oppAggregate,
        IReadOnlyList<CrmOpportunity>? visibleOpportunities,
        Expression<Func<CrmOpportunity, bool>> oppPredicate,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var leadGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        var leadPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmLead>(
            tenantId,
            callerUserId,
            callerTeamIds,
            leadGrants
        );

        IReadOnlyList<Guid>? visibleLeadIds = null;
        int totalLeads,
            newCount,
            workingCount,
            qualifiedCount,
            convertedCount,
            disqualifiedCount;

        var leadAggregate = await _leadRepository.GetScopedFunnelAggregateAsync(leadPredicate, ct);
        if (leadAggregate is not null)
        {
            totalLeads = leadAggregate.TotalLeads;
            newCount = leadAggregate.NewCount;
            workingCount = leadAggregate.WorkingCount;
            qualifiedCount = leadAggregate.QualifiedCount;
            convertedCount = leadAggregate.ConvertedCount;
            disqualifiedCount = leadAggregate.DisqualifiedCount;
        }
        else
        {
            var visibleLeads = new List<CrmLead>();
            for (var page = 1; page <= MaxSafetyPages; page++)
            {
                var (pageLeads, totalLeadCount) = await _leadRepository.GetPagedAsync(
                    page,
                    MaxReportPageSize,
                    leadPredicate,
                    null,
                    null,
                    false,
                    false,
                    ct
                );

                if (pageLeads.Count == 0)
                {
                    break;
                }

                visibleLeads.AddRange(pageLeads);
                if (visibleLeads.Count >= totalLeadCount || pageLeads.Count < MaxReportPageSize)
                {
                    break;
                }
            }

            visibleLeadIds = visibleLeads.Select(l => l.Id).ToList();
            totalLeads = visibleLeads.Count;
            newCount = visibleLeads.Count(l => l.Status == LeadStatus.New);
            workingCount = visibleLeads.Count(l => l.Status == LeadStatus.Working);
            qualifiedCount = visibleLeads.Count(l => l.Status == LeadStatus.Qualified);
            convertedCount = visibleLeads.Count(l => l.Status == LeadStatus.Converted);
            disqualifiedCount = visibleLeads.Count(l => l.Status == LeadStatus.Disqualified);
        }

        var progressedOrQualified = qualifiedCount + convertedCount;
        var qualificationRate =
            totalLeads > 0 ? Math.Round((decimal)progressedOrQualified / totalLeads * 100m, 1) : 0m;
        var conversionRate =
            totalLeads > 0 ? Math.Round((decimal)convertedCount / totalLeads * 100m, 1) : 0m;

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

        WinLossSummaryDto winLoss;
        if (oppAggregate is not null)
        {
            var aggWinRate =
                oppAggregate.TotalClosedCount > 0
                    ? Math.Round(
                        (decimal)oppAggregate.WonCount / oppAggregate.TotalClosedCount * 100m,
                        1
                    )
                    : 0m;
            winLoss = new WinLossSummaryDto(
                TotalClosedCount: oppAggregate.TotalClosedCount,
                WonCount: oppAggregate.WonCount,
                LostCount: oppAggregate.LostCount,
                WinRatePercent: aggWinRate,
                AverageDealCycleDays: oppAggregate.AverageDealCycleDays
            );
        }
        else
        {
            var opps = visibleOpportunities ?? Array.Empty<CrmOpportunity>();
            var wonDeals = opps.Where(o => o.Status == OpportunityStatus.Won).ToList();
            var lostDeals = opps.Where(o => o.Status == OpportunityStatus.Lost).ToList();
            var totalClosed = wonDeals.Count + lostDeals.Count;
            var winRate =
                totalClosed > 0 ? Math.Round((decimal)wonDeals.Count / totalClosed * 100m, 1) : 0m;

            var closedWithDates = opps.Where(o =>
                    (o.Status == OpportunityStatus.Won || o.Status == OpportunityStatus.Lost)
                    && o.ClosedAtUtc.HasValue
                )
                .Select(o => Math.Max(1.0, (o.ClosedAtUtc!.Value - o.CreatedAt).TotalDays))
                .ToList();

            var avgCycleDays =
                closedWithDates.Count > 0 ? Math.Round((decimal)closedWithDates.Average(), 1) : 0m;

            winLoss = new WinLossSummaryDto(
                TotalClosedCount: totalClosed,
                WonCount: wonDeals.Count,
                LostCount: lostDeals.Count,
                WinRatePercent: winRate,
                AverageDealCycleDays: avgCycleDays
            );
        }

        ActivitySummaryDto activitySummary;
        if (_activityRepository is not null)
        {
            var accountGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                CrmGrantEntityType.Account,
                ct
            );
            var accountPredicate = _visibilityPolicy.BuildVisibilityPredicate<CrmAccountContactRef>(
                tenantId,
                callerUserId,
                callerTeamIds,
                accountGrants
            );
            var activityAggregate =
                await _activityRepository.GetScopedActivitySummaryAggregateAsync(
                    tenantId,
                    callerUserId,
                    leadPredicate,
                    accountPredicate,
                    oppPredicate,
                    ct
                );

            if (activityAggregate is not null)
            {
                activitySummary = new ActivitySummaryDto(
                    TotalActivitiesCount: activityAggregate.TotalActivitiesCount,
                    NotesCount: activityAggregate.NotesCount,
                    CallsCount: activityAggregate.CallsCount,
                    MeetingsCount: activityAggregate.MeetingsCount,
                    CommunicationsSentCount: activityAggregate.CommunicationsSentCount,
                    FollowUpsScheduledCount: activityAggregate.FollowUpsScheduledCount
                );
            }
            else
            {
                activitySummary = await BuildActivitySummaryFallbackAsync(
                    tenantId,
                    callerUserId,
                    visibleOpportunities ?? Array.Empty<CrmOpportunity>(),
                    visibleLeadIds ?? Array.Empty<Guid>(),
                    ct
                );
            }
        }
        else
        {
            activitySummary = new ActivitySummaryDto(0, 0, 0, 0, 0, 0);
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

    private async Task<ActivitySummaryDto> BuildActivitySummaryFallbackAsync(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyList<CrmOpportunity> visibleOpportunities,
        IReadOnlyList<Guid> visibleLeadIdList,
        CancellationToken ct
    )
    {
        var allActivities = new List<CrmSalesActivity>();
        for (var page = 1; page <= MaxSafetyPages; page++)
        {
            var (pageActivities, totalActivityCount) =
                await _activityRepository!.GetPagedActivitiesAsync(
                    page,
                    MaxReportPageSize,
                    null,
                    null,
                    null,
                    null,
                    ct
                );

            if (pageActivities.Count == 0)
            {
                break;
            }

            allActivities.AddRange(pageActivities);
            if (
                allActivities.Count >= totalActivityCount
                || pageActivities.Count < MaxReportPageSize
            )
            {
                break;
            }
        }

        var visibleOppIds = visibleOpportunities.Select(o => o.Id).ToHashSet();
        var visibleLeadIds = visibleLeadIdList.ToHashSet();
        var visibleAccountIds = visibleOpportunities
            .Where(o => o.AccountId.HasValue)
            .Select(o => o.AccountId!.Value)
            .ToHashSet();

        var scopedActivities = allActivities
            .Where(a =>
                a.TenantId == tenantId
                && (
                    a.OpportunityId.HasValue
                    || a.LeadId.HasValue
                    || a.AccountId.HasValue
                    || a.ActorUserId == callerUserId
                )
                && (!a.OpportunityId.HasValue || visibleOppIds.Contains(a.OpportunityId.Value))
                && (!a.LeadId.HasValue || visibleLeadIds.Contains(a.LeadId.Value))
                && (!a.AccountId.HasValue || visibleAccountIds.Contains(a.AccountId.Value))
            )
            .Select(a => new
            {
                a.ActivityKind,
                HasCommRef = a.CommunicationRefId.HasValue,
                HasWorkItemRef = a.WorkItemRefId.HasValue,
            })
            .ToList();

        return new ActivitySummaryDto(
            TotalActivitiesCount: scopedActivities.Count,
            NotesCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.Note),
            CallsCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.CallLog),
            MeetingsCount: scopedActivities.Count(a =>
                a.ActivityKind == SalesActivityKind.MeetingLog
            ),
            CommunicationsSentCount: scopedActivities.Count(a =>
                a.ActivityKind == SalesActivityKind.CommunicationSent || a.HasCommRef
            ),
            FollowUpsScheduledCount: scopedActivities.Count(a =>
                a.ActivityKind == SalesActivityKind.FollowUpLinked || a.HasWorkItemRef
            )
        );
    }
}
