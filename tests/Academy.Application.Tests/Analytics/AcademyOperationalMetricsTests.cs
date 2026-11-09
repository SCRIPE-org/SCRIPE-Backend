using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using System.Linq.Expressions;
using AwesomeAssertions;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Analytics;

public class AcademyOperationalMetricsTests
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
    private readonly IAcademyRepository<AcademyProgram> _programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
    private readonly IAcademyRepository<AcademySeason> _seasonRepo = Substitute.For<IAcademyRepository<AcademySeason>>();
    private readonly IAcademyRepository<TrainingGroup> _groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
    private readonly IAcademyRepository<GroupMembership> _membershipRepo = Substitute.For<IAcademyRepository<GroupMembership>>();
    private readonly IAcademyRepository<AcademyTrial> _trialRepo = Substitute.For<IAcademyRepository<AcademyTrial>>();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _sportFootballId = Guid.NewGuid();
    private readonly Guid _sportSwimmingId = Guid.NewGuid();
    private readonly Guid _programFootballId = Guid.NewGuid();
    private readonly Guid _programSwimmingId = Guid.NewGuid();
    private readonly Guid _offeringFootballId = Guid.NewGuid();
    private readonly Guid _offeringSwimmingId = Guid.NewGuid();
    private readonly Guid _multiSportAthleteId = Guid.NewGuid();

    public AcademyOperationalMetricsTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.IsAdmin.Returns(true);

        var progFootball = new AcademyProgram
        {
            Id = _programFootballId,
            TenantId = _tenantId,
            SportId = _sportFootballId,
            NameEn = "Football Academy",
            NameAr = "أكاديمية كرة القدم",
            Status = ProgramStatus.Published
        };

        var progSwimming = new AcademyProgram
        {
            Id = _programSwimmingId,
            TenantId = _tenantId,
            SportId = _sportSwimmingId,
            NameEn = "Swimming Academy",
            NameAr = "أكاديمية السباحة",
            Status = ProgramStatus.Published
        };

        var offFootball = new ProgramOffering
        {
            Id = _offeringFootballId,
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = _branchId,
            NameEn = "Football Term 1",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment
        };

        var offSwimming = new ProgramOffering
        {
            Id = _offeringSwimmingId,
            TenantId = _tenantId,
            ProgramId = _programSwimmingId,
            BranchId = _branchId,
            NameEn = "Swimming Term 1",
            MaxCapacity = 10,
            Status = OfferingStatus.OpenForEnrollment
        };

        _offeringRepo.FindAsync(Arg.Any<Expression<Func<ProgramOffering, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ProgramOffering> { offFootball, offSwimming });

        _programRepo.FindAsync(Arg.Any<Expression<Func<AcademyProgram, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyProgram> { progFootball, progSwimming });

        _seasonRepo.FindAsync(Arg.Any<Expression<Func<AcademySeason, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademySeason>());

        _athleteRepo.FindAsync(Arg.Any<Expression<Func<AcademyAthlete, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyAthlete>
            {
                new AcademyAthlete { Id = _multiSportAthleteId, TenantId = _tenantId, FirstNameEn = "Zaid", LastNameEn = "Ali" }
            });

        _mediator.Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AcademyFeesReceivablesResponse(
                Array.Empty<AcademyFeeReceivableItemDto>(),
                new List<AcademyFeesSummaryByCurrencyDto>
                {
                    new AcademyFeesSummaryByCurrencyDto("SAR", 3000m, 1500m, 1500m, 0m, 2, 1, 1, 0, 0, 0)
                },
                2, 1, 1, DateTime.UtcNow, Array.Empty<string>())));
    }

    [Fact]
    public async Task A8_01_ShouldDeduplicateUniqueAthletesAcrossMultiSportEnrollments()
    {
        // Arrange: one athlete enrolled in BOTH Football and Swimming
        var enrollFootball = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _multiSportAthleteId,
            OfferingId = _offeringFootballId,
            Status = EnrollmentStatus.Active,
            PriceAmount = 1500m,
            PriceCurrency = "SAR"
        };

        var enrollSwimming = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _multiSportAthleteId,
            OfferingId = _offeringSwimmingId,
            Status = EnrollmentStatus.Active,
            PriceAmount = 1500m,
            PriceCurrency = "SAR"
        };

        _enrollmentRepo.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyEnrollment> { enrollFootball, enrollSwimming });

        _groupRepo.FindAsync(Arg.Any<Expression<Func<TrainingGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<TrainingGroup>());
        _membershipRepo.FindAsync(Arg.Any<Expression<Func<GroupMembership, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<GroupMembership>());
        _trialRepo.FindAsync(Arg.Any<Expression<Func<AcademyTrial, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo, _offeringRepo, _programRepo, _seasonRepo,
            _groupRepo, _membershipRepo, _trialRepo, _athleteRepo, _mediator, _currentUser);

        // Act
        var result = await handler.Handle(new GetAcademyOperationalMetricsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var metrics = result.Value;

        // Invariant: TotalUniqueAthletes == 1, but ActiveEnrollmentsCount == 2
        metrics.TotalUniqueAthletes.Should().Be(1);
        metrics.ActiveEnrollmentsCount.Should().Be(2);
        metrics.TotalEnrollmentsCount.Should().Be(2);
        metrics.MultiSportAthletesCount.Should().Be(1);

        // Enrollments by sport reflects both sports accurately
        metrics.EnrollmentsBySport.Should().HaveCount(2);
        var footballMetric = metrics.EnrollmentsBySport.First(s => s.SportId == _sportFootballId);
        footballMetric.EnrollmentCount.Should().Be(1);
        footballMetric.UniqueAthletesCount.Should().Be(1);

        var swimmingMetric = metrics.EnrollmentsBySport.First(s => s.SportId == _sportSwimmingId);
        swimmingMetric.EnrollmentCount.Should().Be(1);
        swimmingMetric.UniqueAthletesCount.Should().Be(1);
    }

    [Fact]
    public async Task A8_02_ShouldAccuratelyCalculateEffectiveDatedGroupCapacityAndFillRate()
    {
        // Arrange
        var group1Id = Guid.NewGuid();
        var group2Id = Guid.NewGuid();

        var group1 = new TrainingGroup
        {
            Id = group1Id,
            TenantId = _tenantId,
            OfferingId = _offeringFootballId,
            NameEn = "Group A (Full)",
            MaxCapacity = 10,
            MinCapacity = 1,
            Status = TrainingGroupStatus.Active
        };

        var group2Empty = new TrainingGroup
        {
            Id = group2Id,
            TenantId = _tenantId,
            OfferingId = _offeringFootballId,
            NameEn = "Group B (Empty)",
            MaxCapacity = 10,
            MinCapacity = 1,
            Status = TrainingGroupStatus.Active
        };

        _groupRepo.FindAsync(Arg.Any<Expression<Func<TrainingGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<TrainingGroup> { group1, group2Empty });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 8 active members within effective dates
        var activeMemberships = Enumerable.Range(0, 8).Select(_ => new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = group1Id,
            StartDate = today.AddDays(-30),
            EndDate = today.AddDays(30),
            Status = GroupMembershipStatus.Active
        }).ToList();

        // 2 expired memberships (EndDate in the past) - must NOT be counted in active roster!
        var expiredMemberships = Enumerable.Range(0, 2).Select(_ => new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = group1Id,
            StartDate = today.AddDays(-60),
            EndDate = today.AddDays(-1),
            Status = GroupMembershipStatus.Active
        }).ToList();

        var allMemberships = activeMemberships.Concat(expiredMemberships).ToList();

        _membershipRepo.FindAsync(Arg.Any<Expression<Func<GroupMembership, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(allMemberships);

        _enrollmentRepo.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyEnrollment>());
        _trialRepo.FindAsync(Arg.Any<Expression<Func<AcademyTrial, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo, _offeringRepo, _programRepo, _seasonRepo,
            _groupRepo, _membershipRepo, _trialRepo, _athleteRepo, _mediator, _currentUser);

        // Act
        var result = await handler.Handle(new GetAcademyOperationalMetricsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var util = result.Value.GroupCapacityUtilization;

        util.TotalGroups.Should().Be(2);
        util.TotalCapacity.Should().Be(20);
        // Effective-dated members: exactly 8 (expired 2 are excluded)
        util.TotalActiveMembers.Should().Be(8);
        util.AverageFillRatePercent.Should().Be(40.0m); // 8 / 20 = 40%

        var detailGroup1 = util.Groups.First(g => g.GroupId == group1Id);
        detailGroup1.ActiveMembers.Should().Be(8);
        detailGroup1.FillRatePercent.Should().Be(80.0m); // 8 / 10 = 80%

        var detailGroup2 = util.Groups.First(g => g.GroupId == group2Id);
        detailGroup2.FillRatePercent.Should().Be(0.0m); // 0 / 10 = 0%, not treated as 100%
    }

    [Fact]
    public async Task A8_07_ShouldExplicitlyDeferCodexS5S6MetricsWithoutFabrication()
    {
        // Arrange
        _enrollmentRepo.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyEnrollment>());
        _groupRepo.FindAsync(Arg.Any<Expression<Func<TrainingGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<TrainingGroup>());
        _membershipRepo.FindAsync(Arg.Any<Expression<Func<GroupMembership, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<GroupMembership>());
        _trialRepo.FindAsync(Arg.Any<Expression<Func<AcademyTrial, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo, _offeringRepo, _programRepo, _seasonRepo,
            _groupRepo, _membershipRepo, _trialRepo, _athleteRepo, _mediator, _currentUser);

        // Act
        var result = await handler.Handle(new GetAcademyOperationalMetricsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var deferred = result.Value.DeferredCodexMetrics;

        deferred.Status.Should().Be("DEFERRED_PENDING_CODEX_S5_S6");
        deferred.AttendanceRatePercent.Should().BeNull();
        deferred.CoachSessionWorkloadHours.Should().BeNull();
        deferred.SessionUtilizationRatePercent.Should().BeNull();
        deferred.ExpectedMetrics.Should().Contain("AttendanceRatePercent");
        deferred.ExpectedMetrics.Should().Contain("CoachSessionWorkloadHours");
        deferred.ExpectedMetrics.Should().Contain("SessionUtilizationRatePercent");
    }

    [Fact]
    public async Task A8_05_WhenBranchIdOmitted_ShouldAggregateOnlyAuthorizedBranchSet()
    {
        // Arrange
        var branchAuthorizedId = Guid.NewGuid();
        var branchUnauthorizedId = Guid.NewGuid();

        var offAuthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = branchAuthorizedId,
            NameEn = "Football Authorized Branch",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment
        };
        var offUnauthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = branchUnauthorizedId,
            NameEn = "Football Unauthorized Branch",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment
        };

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo.FindAsync(Arg.Any<Expression<Func<ProgramOffering, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ProgramOffering> { offAuthorized, offUnauthorized });

        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsAdmin.Returns(false);
        branchRestrictedUser.IsSuperAdmin.Returns(false);
        branchRestrictedUser.IsSystemProtectedAdmin.Returns(false);
        branchRestrictedUser.HasRole(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.GetClaim("branch_id").Returns(branchAuthorizedId.ToString());

        var enrollments = new List<AcademyEnrollment>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offAuthorized.Id,
                AthleteId = Guid.NewGuid(),
                Status = EnrollmentStatus.Active
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offUnauthorized.Id,
                AthleteId = Guid.NewGuid(),
                Status = EnrollmentStatus.Active
            }
        };

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<AcademyEnrollment, bool>>>().Compile();
                return enrollments.Where(predicate).ToList();
            });

        _groupRepo.FindAsync(Arg.Any<Expression<Func<TrainingGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<TrainingGroup>());
        _membershipRepo.FindAsync(Arg.Any<Expression<Func<GroupMembership, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<GroupMembership>());
        _trialRepo.FindAsync(Arg.Any<Expression<Func<AcademyTrial, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyTrial>());
        _athleteRepo.FindAsync(Arg.Any<Expression<Func<AcademyAthlete, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyAthlete>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            enrollmentRepo, offeringRepo, _programRepo, _seasonRepo,
            _groupRepo, _membershipRepo, _trialRepo, _athleteRepo, _mediator, branchRestrictedUser);

        // Act: Request without BranchId
        var result = await handler.Handle(new GetAcademyOperationalMetricsQuery(BranchId: null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveEnrollmentsCount.Should().Be(1);
        result.Value.EnrollmentsByBranch.Should().ContainSingle(b => b.BranchId == branchAuthorizedId);
        result.Value.EnrollmentsByBranch.Should().NotContain(b => b.BranchId == branchUnauthorizedId);
    }
}
