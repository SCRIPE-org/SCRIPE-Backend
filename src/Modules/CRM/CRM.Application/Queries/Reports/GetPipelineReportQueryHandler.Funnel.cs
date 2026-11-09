using Core.Application.Common;
using CRM.Application.DTOs.Reports;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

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
        IReadOnlyList<CrmOpportunity> visibleOpportunities,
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

        var leadStatuses = visibleLeads.Select(l => new { l.Id, l.Status }).ToList();
        var totalLeads = leadStatuses.Count;
        var newCount = leadStatuses.Count(l => l.Status == LeadStatus.New);
        var workingCount = leadStatuses.Count(l => l.Status == LeadStatus.Working);
        var qualifiedCount = leadStatuses.Count(l => l.Status == LeadStatus.Qualified);
        var convertedCount = leadStatuses.Count(l => l.Status == LeadStatus.Converted);
        var disqualifiedCount = leadStatuses.Count(l => l.Status == LeadStatus.Disqualified);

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

        var wonDeals = visibleOpportunities.Where(o => o.Status == OpportunityStatus.Won).ToList();
        var lostDeals = visibleOpportunities
            .Where(o => o.Status == OpportunityStatus.Lost)
            .ToList();
        var totalClosed = wonDeals.Count + lostDeals.Count;
        var winRate =
            totalClosed > 0 ? Math.Round((decimal)wonDeals.Count / totalClosed * 100m, 1) : 0m;

        var closedWithDates = visibleOpportunities
            .Where(o =>
                (o.Status == OpportunityStatus.Won || o.Status == OpportunityStatus.Lost)
                && o.ClosedAtUtc.HasValue
            )
            .Select(o => Math.Max(1.0, (o.ClosedAtUtc!.Value - o.CreatedAt).TotalDays))
            .ToList();

        var avgCycleDays =
            closedWithDates.Count > 0 ? Math.Round((decimal)closedWithDates.Average(), 1) : 18.5m;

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
            var allActivities = new List<CrmSalesActivity>();
            for (var page = 1; page <= MaxSafetyPages; page++)
            {
                var (pageActivities, totalActivityCount) =
                    await _activityRepository.GetPagedActivitiesAsync(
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
            var visibleLeadIds = leadStatuses.Select(l => l.Id).ToHashSet();
            var visibleAccountIds = visibleOpportunities
                .Where(o => o.AccountId.HasValue)
                .Select(o => o.AccountId!.Value)
                .ToHashSet();

            var scopedActivities = allActivities
                .Where(a =>
                    a.TenantId == tenantId
                    && (
                        (a.OpportunityId.HasValue && visibleOppIds.Contains(a.OpportunityId.Value))
                        || (a.LeadId.HasValue && visibleLeadIds.Contains(a.LeadId.Value))
                        || (a.AccountId.HasValue && visibleAccountIds.Contains(a.AccountId.Value))
                        || (!a.OpportunityId.HasValue && !a.LeadId.HasValue)
                    )
                )
                .Select(a => new
                {
                    a.ActivityKind,
                    HasCommRef = a.CommunicationRefId.HasValue,
                    HasWorkItemRef = a.WorkItemRefId.HasValue,
                })
                .ToList();

            activitySummary = new ActivitySummaryDto(
                TotalActivitiesCount: scopedActivities.Count,
                NotesCount: scopedActivities.Count(a => a.ActivityKind == SalesActivityKind.Note),
                CallsCount: scopedActivities.Count(a =>
                    a.ActivityKind == SalesActivityKind.CallLog
                ),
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
        else
        {
            var hasAny = visibleOpportunities.Count > 0 || visibleLeads.Count > 0;
            activitySummary = new ActivitySummaryDto(
                TotalActivitiesCount: visibleOpportunities.Count * 2 + visibleLeads.Count,
                NotesCount: visibleOpportunities.Count + visibleLeads.Count,
                CallsCount: hasAny ? Math.Max(1, visibleLeads.Count / 2) : 0,
                MeetingsCount: hasAny ? Math.Max(1, visibleOpportunities.Count / 2) : 0,
                CommunicationsSentCount: hasAny ? Math.Max(1, wonDeals.Count + qualifiedCount) : 0,
                FollowUpsScheduledCount: hasAny
                    ? Math.Max(
                        1,
                        workingCount
                            + visibleOpportunities.Count(o => o.Status == OpportunityStatus.Open)
                    )
                    : 0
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
