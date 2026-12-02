using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Queries.Reports;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmPipelineReportsTests
{
    private readonly ICrmOpportunityRepository _opportunityRepository =
        Substitute.For<ICrmOpportunityRepository>();
    private readonly ICrmLeadRepository _leadRepository = Substitute.For<ICrmLeadRepository>();
    private readonly ICrmPipelineRepository _pipelineRepository =
        Substitute.For<ICrmPipelineRepository>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public CrmPipelineReportsTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.HasPermission("crm.reports.read").Returns(true);

        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            Version = 1,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Discovery,
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    ProbabilityPercent = 10,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Qualification,
                    SortOrder = 2,
                    LabelEn = "Qualification",
                    ProbabilityPercent = 25,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.SolutionFit,
                    SortOrder = 3,
                    LabelEn = "Solution Fit",
                    ProbabilityPercent = 50,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Proposal,
                    SortOrder = 4,
                    LabelEn = "Proposal",
                    ProbabilityPercent = 75,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Negotiation,
                    SortOrder = 5,
                    LabelEn = "Negotiation",
                    ProbabilityPercent = 90,
                },
            },
        };

        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        _visibilityPolicy
            .ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);

        _visibilityPolicy
            .BuildVisibilityPredicate<CrmOpportunity>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => true);

        _visibilityPolicy
            .BuildVisibilityPredicate<CrmLead>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => true);
    }

    [Fact]
    public async Task Handle_MultiCurrencyOpportunities_NeverSumsAcrossCurrenciesAndComputesLeadFunnel()
    {
        var opps = new List<CrmOpportunity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "SAR Deal 1",
                StageKey = DefaultStageKeys.Discovery,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 100_000m,
                CurrencyCode = "SAR",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "SAR Won",
                StageKey = DefaultStageKeys.Negotiation,
                Status = OpportunityStatus.Won,
                EstimatedAmount = 250_000m,
                CurrencyCode = "SAR",
                CreatedAt = DateTime.UtcNow.AddDays(-10),
                ClosedAtUtc = DateTime.UtcNow,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "USD Deal 1",
                StageKey = DefaultStageKeys.Proposal,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 50_000m,
                CurrencyCode = "USD",
            },
        };

        var leads = new List<CrmLead>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Lead 1",
                Status = LeadStatus.New,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Lead 2",
                Status = LeadStatus.Working,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Lead 3",
                Status = LeadStatus.Qualified,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "Lead 4",
                Status = LeadStatus.Converted,
            },
        };

        _opportunityRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((opps, opps.Count));

        _leadRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmLead, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<LeadStatus?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((leads, leads.Count));

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var sut = new GetPipelineReportQueryHandler(
            _opportunityRepository,
            _leadRepository,
            _pipelineRepository,
            _visibilityPolicy,
            _currentUser,
            _restrictedFieldsResolver
        );

        var result = await sut.Handle(new GetPipelineReportQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsAmountMasked.Should().BeFalse();
        result.Value.CurrencyBreakdowns.Should().HaveCount(2);

        var sarBucket = result.Value.CurrencyBreakdowns.Single(b => b.CurrencyCode == "SAR");
        sarBucket.TotalOpenAmount.Should().Be(100_000m);
        sarBucket.TotalWeightedAmount.Should().Be(10_000m); // 10% of 100k
        sarBucket.TotalWonAmount.Should().Be(250_000m);
        sarBucket.OpenDealsCount.Should().Be(1);
        sarBucket.WonDealsCount.Should().Be(1);

        var usdBucket = result.Value.CurrencyBreakdowns.Single(b => b.CurrencyCode == "USD");
        usdBucket.TotalOpenAmount.Should().Be(50_000m);
        usdBucket.TotalWeightedAmount.Should().Be(37_500m); // 75% of 50k

        result.Value.LeadFunnel.TotalLeads.Should().Be(4);
        result.Value.LeadFunnel.QualificationRatePercent.Should().Be(50.0m);
        result.Value.LeadFunnel.ConversionRatePercent.Should().Be(25.0m);
        result.Value.WinLoss.WonCount.Should().Be(1);
        result.Value.WinLoss.WinRatePercent.Should().Be(100.0m);
    }

    [Fact]
    public async Task Handle_WhenEstimatedAmountMaskedByFls_ZeroesMonetaryTotalsAndSetsMaskFlag()
    {
        var opps = new List<CrmOpportunity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = "SAR Deal",
                StageKey = DefaultStageKeys.Discovery,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 999_000m,
                CurrencyCode = "SAR",
            },
        };

        _opportunityRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((opps, 1));

        _leadRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmLead, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<LeadStatus?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmLead>(), 0));

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "estimatedAmount" });

        var sut = new GetPipelineReportQueryHandler(
            _opportunityRepository,
            _leadRepository,
            _pipelineRepository,
            _visibilityPolicy,
            _currentUser,
            _restrictedFieldsResolver
        );

        var result = await sut.Handle(new GetPipelineReportQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsAmountMasked.Should().BeTrue();
        result.Value.CurrencyBreakdowns.Single().TotalOpenAmount.Should().Be(0m);
    }

    [Fact]
    public async Task Handle_WhenActivityRepositoryProvided_AggregatesRealSalesActivitiesByKind()
    {
        var activityRepository = Substitute.For<ICrmSalesActivityRepository>();

        _opportunityRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmOpportunity>(), 0));

        _leadRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmLead, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<LeadStatus?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmLead>(), 0));

        var activities = new List<CrmSalesActivity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorUserId = _userId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Note 1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorUserId = _userId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Call 1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorUserId = _userId,
                ActivityKind = SalesActivityKind.MeetingLog,
                Summary = "Meeting 1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorUserId = _userId,
                ActivityKind = SalesActivityKind.CommunicationSent,
                Summary = "Email 1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActorUserId = _userId,
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = "FollowUp 1",
            },
        };

        activityRepository
            .GetPagedActivitiesAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<SalesActivityKind?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((activities, activities.Count));

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var sut = new GetPipelineReportQueryHandler(
            _opportunityRepository,
            _leadRepository,
            _pipelineRepository,
            _visibilityPolicy,
            _currentUser,
            _restrictedFieldsResolver,
            activityRepository
        );

        var result = await sut.Handle(new GetPipelineReportQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Activities.TotalActivitiesCount.Should().Be(5);
        result.Value.Activities.NotesCount.Should().Be(1);
        result.Value.Activities.CallsCount.Should().Be(1);
        result.Value.Activities.MeetingsCount.Should().Be(1);
        result.Value.Activities.CommunicationsSentCount.Should().Be(1);
        result.Value.Activities.FollowUpsScheduledCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenRecordsExceedSinglePageOf100_PaginatesAllPagesWithoutTruncation()
    {
        var page1Opps = Enumerable
            .Range(1, 100)
            .Select(i => new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = $"Deal {i}",
                StageKey = DefaultStageKeys.Discovery,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 1_000m,
                CurrencyCode = "SAR",
            })
            .ToList();

        var page2Opps = Enumerable
            .Range(101, 35)
            .Select(i => new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                Title = $"Deal {i}",
                StageKey = DefaultStageKeys.Discovery,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 1_000m,
                CurrencyCode = "SAR",
            })
            .ToList();

        _opportunityRepository
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((page1Opps, 135));

        _opportunityRepository
            .GetPagedAsync(
                2,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<OpportunityStatus?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((page2Opps, 135));

        _leadRepository
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Expression<Func<CrmLead, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<LeadStatus?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CrmLead>(), 0));

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var sut = new GetPipelineReportQueryHandler(
            _opportunityRepository,
            _leadRepository,
            _pipelineRepository,
            _visibilityPolicy,
            _currentUser,
            _restrictedFieldsResolver
        );

        var result = await sut.Handle(new GetPipelineReportQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var sarBreakdown = result.Value.CurrencyBreakdowns.Single();
        sarBreakdown.OpenDealsCount.Should().Be(135);
        sarBreakdown.TotalOpenAmount.Should().Be(135_000m);
        sarBreakdown
            .Stages.Single(s => s.StageKey == DefaultStageKeys.Discovery)
            .DealCount.Should()
            .Be(135);
    }
}
