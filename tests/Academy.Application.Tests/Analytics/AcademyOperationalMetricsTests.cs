using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Analytics;

public class AcademyOperationalMetricsTests
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepo = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepo = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepo = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyRepository<AcademySeason> _seasonRepo = Substitute.For<
        IAcademyRepository<AcademySeason>
    >();
    private readonly IAcademyRepository<TrainingGroup> _groupRepo = Substitute.For<
        IAcademyRepository<TrainingGroup>
    >();
    private readonly IAcademyRepository<GroupMembership> _membershipRepo = Substitute.For<
        IAcademyRepository<GroupMembership>
    >();
    private readonly IAcademyRepository<AcademyTrial> _trialRepo = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepo = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<TrainingSession> _sessionRepo = Substitute.For<
        IAcademyRepository<TrainingSession>
    >();
    private readonly IAcademyRepository<SessionAttendance> _attendanceRepo = Substitute.For<
        IAcademyRepository<SessionAttendance>
    >();
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISportsCoreContract _sportsContract =
        AcademyTestDoubles.DefaultSportsContract();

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
        _currentUser.IsOperationalUser.Returns(true);

        var progFootball = new AcademyProgram
        {
            Id = _programFootballId,
            TenantId = _tenantId,
            SportId = _sportFootballId,
            NameEn = "Football Academy",
            NameAr = "أكاديمية كرة القدم",
            Status = ProgramStatus.Published,
        };

        var progSwimming = new AcademyProgram
        {
            Id = _programSwimmingId,
            TenantId = _tenantId,
            SportId = _sportSwimmingId,
            NameEn = "Swimming Academy",
            NameAr = "أكاديمية السباحة",
            Status = ProgramStatus.Published,
        };

        var offFootball = new ProgramOffering
        {
            Id = _offeringFootballId,
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = _branchId,
            NameEn = "Football Term 1",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var offSwimming = new ProgramOffering
        {
            Id = _offeringSwimmingId,
            TenantId = _tenantId,
            ProgramId = _programSwimmingId,
            BranchId = _branchId,
            NameEn = "Swimming Term 1",
            MaxCapacity = 10,
            Status = OfferingStatus.OpenForEnrollment,
        };

        _offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offFootball, offSwimming });

        _programRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyProgram> { progFootball, progSwimming });

        _seasonRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademySeason, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademySeason>());

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<AcademyAthlete>
                {
                    new AcademyAthlete
                    {
                        Id = _multiSportAthleteId,
                        TenantId = _tenantId,
                        FirstNameEn = "Zaid",
                        LastNameEn = "Ali",
                    },
                }
            );

        _mediator
            .Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AcademyFeesReceivablesResponse(
                        Array.Empty<AcademyFeeReceivableItemDto>(),
                        new List<AcademyFeesSummaryByCurrencyDto>
                        {
                            new AcademyFeesSummaryByCurrencyDto(
                                "SAR",
                                3000m,
                                1500m,
                                1500m,
                                0m,
                                2,
                                1,
                                1,
                                0,
                                0,
                                0
                            ),
                        },
                        2,
                        1,
                        1,
                        DateTime.UtcNow,
                        Array.Empty<string>()
                    )
                )
            );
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
            PriceCurrency = "SAR",
        };

        var enrollSwimming = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _multiSportAthleteId,
            OfferingId = _offeringSwimmingId,
            Status = EnrollmentStatus.Active,
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment> { enrollFootball, enrollSwimming });

        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup>());
        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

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
            Status = TrainingGroupStatus.Active,
        };

        var group2Empty = new TrainingGroup
        {
            Id = group2Id,
            TenantId = _tenantId,
            OfferingId = _offeringFootballId,
            NameEn = "Group B (Empty)",
            MaxCapacity = 10,
            MinCapacity = 1,
            Status = TrainingGroupStatus.Active,
        };

        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup> { group1, group2Empty });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 8 active members within effective dates
        var activeMemberships = Enumerable
            .Range(0, 8)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group1Id,
                StartDate = today.AddDays(-30),
                EndDate = today.AddDays(30),
                Status = GroupMembershipStatus.Active,
            })
            .ToList();

        // 2 expired memberships (EndDate in the past) - must NOT be counted in active roster!
        var expiredMemberships = Enumerable
            .Range(0, 2)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group1Id,
                StartDate = today.AddDays(-60),
                EndDate = today.AddDays(-1),
                Status = GroupMembershipStatus.Active,
            })
            .ToList();

        var allMemberships = activeMemberships.Concat(expiredMemberships).ToList();

        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(allMemberships);

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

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
    public async Task A8_07_ShouldComputeLiveSessionMetricsWithoutCodexDeferral()
    {
        // Arrange
        var startUtc = new DateTime(2026, 11, 10, 16, 0, 0, DateTimeKind.Utc);
        var completedSession = new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchId,
            GroupId = Guid.NewGuid(),
            OfferingId = _offeringFootballId,
            StartUtc = startUtc,
            EndUtc = startUtc.AddHours(2),
            TimeZoneId = "UTC",
            OccurrenceDate = DateOnly.FromDateTime(startUtc),
            LocationMode = TrainingSessionLocationMode.ExternalLocation,
        };
        completedSession.TryTransition(TrainingSessionStatus.InProgress, null);
        completedSession.TryTransition(TrainingSessionStatus.Completed, null);

        var scheduledSession = new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchId,
            GroupId = Guid.NewGuid(),
            OfferingId = _offeringFootballId,
            StartUtc = startUtc.AddDays(1),
            EndUtc = startUtc.AddDays(1).AddHours(1),
            TimeZoneId = "UTC",
            OccurrenceDate = DateOnly.FromDateTime(startUtc.AddDays(1)),
            LocationMode = TrainingSessionLocationMode.ExternalLocation,
        };

        var present = new SessionAttendance
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SessionId = completedSession.Id,
            AthleteId = _multiSportAthleteId,
        };
        present.Record(AttendanceStatus.Present, null, Guid.NewGuid(), startUtc);

        var absent = new SessionAttendance
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SessionId = completedSession.Id,
            AthleteId = Guid.NewGuid(),
        };
        absent.Record(
            AttendanceStatus.AbsentUnexcused,
            "Unexcused absence",
            Guid.NewGuid(),
            startUtc
        );

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup>());
        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());
        _sessionRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingSession, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingSession> { completedSession, scheduledSession });
        _attendanceRepo
            .FindAsync(
                Arg.Any<Expression<Func<SessionAttendance, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<SessionAttendance> { present, absent });

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var live = result.Value.SessionMetrics;
        live.Should().NotBeNull();
        live!.TotalScheduledSessions.Should().Be(1);
        live.TotalCompletedSessions.Should().Be(1);
        live.RecordedAttendanceCount.Should().Be(2);
        live.PresentOrLateCount.Should().Be(1);
        live.AttendanceRatePercent.Should().Be(50.0m);
        live.CoachSessionWorkloadHours.Should().Be(3.0m);
        live.SessionUtilizationRatePercent.Should().Be(50.0m);
        live.IncludedMetrics.Should().Contain("AttendanceRatePercent");
        live.IncludedMetrics.Should().Contain("CoachSessionWorkloadHours");
        live.IncludedMetrics.Should().Contain("SessionUtilizationRatePercent");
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
            Status = OfferingStatus.OpenForEnrollment,
        };
        var offUnauthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = branchUnauthorizedId,
            NameEn = "Football Unauthorized Branch",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offAuthorized, offUnauthorized });

        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsOperationalUser.Returns(false);
        branchRestrictedUser.IsSuperUser.Returns(false);
        branchRestrictedUser.IsSystemProtectedUser.Returns(false);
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
                Status = EnrollmentStatus.Active,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offUnauthorized.Id,
                AthleteId = Guid.NewGuid(),
                Status = EnrollmentStatus.Active,
            },
        };

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<AcademyEnrollment, bool>>>().Compile();
                return enrollments.Where(predicate).ToList();
            });

        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup>());
        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());
        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            enrollmentRepo,
            offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            branchRestrictedUser,
            _sportsContract,
            AcademyTestDoubles.SingleBranchScope(branchAuthorizedId),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act: Request without BranchId
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(BranchId: null),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveEnrollmentsCount.Should().Be(1);
        result
            .Value.EnrollmentsByBranch.Should()
            .ContainSingle(b => b.BranchId == branchAuthorizedId);
        result
            .Value.EnrollmentsByBranch.Should()
            .NotContain(b => b.BranchId == branchUnauthorizedId);
    }

    [Fact]
    public async Task A8_08_BranchRestrictedUser_RequestingUnauthorizedBranch_ShouldReturnForbidden()
    {
        // Arrange
        var branchAuthorizedId = Guid.NewGuid();
        var branchUnauthorizedId = Guid.NewGuid();

        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsOperationalUser.Returns(false);
        branchRestrictedUser.IsSuperUser.Returns(false);
        branchRestrictedUser.IsSystemProtectedUser.Returns(false);
        branchRestrictedUser.HasRole(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.GetClaim("branch_id").Returns(branchAuthorizedId.ToString());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            branchRestrictedUser,
            _sportsContract,
            AcademyTestDoubles.SingleBranchScope(branchAuthorizedId),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act: Restricted user requesting an unauthorized branch
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(BranchId: branchUnauthorizedId),
            CancellationToken.None
        );

        // Assert: Fail-closed with 403 Forbidden
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.Forbidden");
    }

    [Fact]
    public async Task A8_09_TenantWideDirector_WhenNoBranchId_ShouldCountAllTenantRegisteredAthletes()
    {
        // Arrange
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();

        var athletes = new List<AcademyAthlete>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PrimaryBranchId = branchA,
                FirstNameEn = "Athlete A1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PrimaryBranchId = branchA,
                FirstNameEn = "Athlete A2",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PrimaryBranchId = branchB,
                FirstNameEn = "Athlete B1",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PrimaryBranchId = branchB,
                FirstNameEn = "Athlete B2",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PrimaryBranchId = null,
                FirstNameEn = "Athlete Unassigned",
            },
        };

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(athletes);
        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup>());
        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());

        var directorUser = Substitute.For<ICurrentUser>();
        directorUser.TenantId.Returns(_tenantId);
        directorUser.CanAccessTenant(_tenantId).Returns(true);
        directorUser.IsOperationalUser.Returns(false);
        directorUser.IsSuperUser.Returns(false);
        directorUser.IsSystemProtectedUser.Returns(true);
        directorUser.HasRole("AcademyDirector").Returns(true);

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            directorUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act: Director queries tenant without branch filter
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(BranchId: null),
            CancellationToken.None
        );

        // Assert: Aggregates all 5 athletes across all branches
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalRegisteredAthletes.Should().Be(5);
    }

    [Fact]
    public async Task A8_10_BranchRestrictedUser_WhenNoBranchId_ShouldOnlyCountAthletesInAuthorizedBranchScope()
    {
        // Arrange
        var branchAuthorized = Guid.NewGuid();
        var branchUnauthorized = Guid.NewGuid();

        var offAuthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = branchAuthorized,
            NameEn = "Football Authorized",
            Status = OfferingStatus.OpenForEnrollment,
        };
        var offUnauthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programFootballId,
            BranchId = branchUnauthorized,
            NameEn = "Football Unauthorized",
            Status = OfferingStatus.OpenForEnrollment,
        };

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offAuthorized, offUnauthorized });

        var athBranchA1 = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PrimaryBranchId = branchAuthorized,
        };
        var athBranchA2 = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PrimaryBranchId = null,
        }; // enrolled in branchAuthorized
        var athBranchB1 = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PrimaryBranchId = branchUnauthorized,
        };
        var athBranchB2 = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PrimaryBranchId = branchUnauthorized,
        };
        var athBranchB3 = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PrimaryBranchId = branchUnauthorized,
        };

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<AcademyAthlete>
                {
                    athBranchA1,
                    athBranchA2,
                    athBranchB1,
                    athBranchB2,
                    athBranchB3,
                }
            );

        var enrollments = new List<AcademyEnrollment>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offAuthorized.Id,
                AthleteId = athBranchA2.Id,
                Status = EnrollmentStatus.Active,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offUnauthorized.Id,
                AthleteId = athBranchB1.Id,
                Status = EnrollmentStatus.Active,
            },
        };

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<AcademyEnrollment, bool>>>().Compile();
                return enrollments.Where(predicate).ToList();
            });

        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsOperationalUser.Returns(false);
        branchRestrictedUser.IsSuperUser.Returns(false);
        branchRestrictedUser.IsSystemProtectedUser.Returns(false);
        branchRestrictedUser.HasRole(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.GetClaim("branch_id").Returns(branchAuthorized.ToString());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            enrollmentRepo,
            offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            athleteRepo,
            _mediator,
            branchRestrictedUser,
            _sportsContract,
            AcademyTestDoubles.SingleBranchScope(branchAuthorized),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act: Branch restricted user queries without branchId
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(BranchId: null),
            CancellationToken.None
        );

        // Assert: Exactly 2 athletes counted (athBranchA1 by PrimaryBranchId, athBranchA2 by accessible offering enrollment)
        // 3 athletes from Branch B are strictly excluded and not leaked!
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalRegisteredAthletes.Should().Be(2);
    }

    [Fact]
    public async Task A8_11_GroupCapacity_UnequalCapacities_ShouldComputeWeightedFillRate()
    {
        // Arrange: Group 1 (12/15 = 80%), Group 2 (10/10 = 100%)
        // Weighted fill rate: (12 + 10) / (15 + 10) = 22 / 25 = 88.0% (NOT unweighted average 90.0%)
        var group1Id = Guid.NewGuid();
        var group2Id = Guid.NewGuid();

        var group1 = new TrainingGroup
        {
            Id = group1Id,
            TenantId = _tenantId,
            OfferingId = _offeringFootballId,
            NameEn = "Football Group 1",
            MaxCapacity = 15,
            MinCapacity = 8,
            Status = TrainingGroupStatus.Active,
        };

        var group2 = new TrainingGroup
        {
            Id = group2Id,
            TenantId = _tenantId,
            OfferingId = _offeringSwimmingId,
            NameEn = "Swimming Group 1",
            MaxCapacity = 10,
            MinCapacity = 5,
            Status = TrainingGroupStatus.Active,
        };

        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup> { group1, group2 });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Group 1: 12 active memberships
        var group1Members = Enumerable
            .Range(0, 12)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group1Id,
                StartDate = today.AddDays(-10),
                EndDate = today.AddDays(50),
                Status = GroupMembershipStatus.Active,
            });

        // Group 2: 10 active memberships
        var group2Members = Enumerable
            .Range(0, 10)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group2Id,
                StartDate = today.AddDays(-10),
                EndDate = today.AddDays(50),
                Status = GroupMembershipStatus.Active,
            });

        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(group1Members.Concat(group2Members).ToList());

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var util = result.Value.GroupCapacityUtilization;

        util.TotalGroups.Should().Be(2);
        util.TotalCapacity.Should().Be(25);
        util.TotalActiveMembers.Should().Be(22);
        // Correct capacity-weighted fill rate: 22 * 100 / 25 = 88.0%
        util.AverageFillRatePercent.Should().Be(88.0m);

        var g1Detail = util.Groups.First(g => g.GroupId == group1Id);
        g1Detail.ActiveMembers.Should().Be(12);
        g1Detail.FillRatePercent.Should().Be(80.0m);

        var g2Detail = util.Groups.First(g => g.GroupId == group2Id);
        g2Detail.ActiveMembers.Should().Be(10);
        g2Detail.FillRatePercent.Should().Be(100.0m);
    }

    [Fact]
    public async Task A8_12_TrialConversion_ShouldComputeAdmissionDecisionsRate()
    {
        // Arrange: 2 Accepted, 1 Rejected, 3 Attended/Evaluated awaiting decision
        // Admission conversion: Accepted / (Accepted + Rejected) = 2 / (2 + 1) = 66.7%
        var trials = new List<AcademyTrial>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Accepted,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Accepted,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Rejected,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Attended,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Evaluated,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Evaluated,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Scheduled,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = _offeringFootballId,
                Status = TrialStatus.Requested,
            },
        };

        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(trials);
        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup>());
        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership>());

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var funnel = result.Value.TrialFunnel;

        funnel.TotalTrials.Should().Be(8);
        funnel.RequestedCount.Should().Be(1);
        funnel.ScheduledCount.Should().Be(1);
        funnel.CompletedCount.Should().Be(3);
        funnel.AcceptedCount.Should().Be(2);
        funnel.RejectedCount.Should().Be(1);
        // Admission decisions rate: 2 / (2 + 1) = 66.7%
        funnel.ConversionRatePercent.Should().Be(66.7m);
    }

    [Fact]
    public async Task A8_13_ReconciledDataset_ActiveEnrollments_MustMatchActiveGroupMemberships()
    {
        // Arrange: 22 active enrollments (12 Football, 10 Swimming), 2 multi-sport athletes => 20 unique active athletes
        // Exactly matches 22 active group memberships (12 Group 1, 10 Group 2)
        var athletePool = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList();
        var athleteFootballOnly = athletePool.Take(10).ToList();
        var athleteSwimmingOnly = athletePool.Skip(10).Take(8).ToList();
        var athleteMultiSport = athletePool.Skip(18).Take(2).ToList(); // 2 multi-sport athletes

        var enrollments = new List<AcademyEnrollment>();

        // 12 Football enrollments (10 single sport + 2 multi sport)
        foreach (var athId in athleteFootballOnly.Concat(athleteMultiSport))
        {
            enrollments.Add(
                new AcademyEnrollment
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    AthleteId = athId,
                    OfferingId = _offeringFootballId,
                    Status = EnrollmentStatus.Active,
                    PriceAmount = 1500m,
                    PriceCurrency = "SAR",
                }
            );
        }

        // 10 Swimming enrollments (8 single sport + 2 multi sport)
        foreach (var athId in athleteSwimmingOnly.Concat(athleteMultiSport))
        {
            enrollments.Add(
                new AcademyEnrollment
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    AthleteId = athId,
                    OfferingId = _offeringSwimmingId,
                    Status = EnrollmentStatus.Active,
                    PriceAmount = 1500m,
                    PriceCurrency = "SAR",
                }
            );
        }

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(enrollments);

        var group1Id = Guid.NewGuid();
        var group2Id = Guid.NewGuid();

        var group1 = new TrainingGroup
        {
            Id = group1Id,
            TenantId = _tenantId,
            OfferingId = _offeringFootballId,
            NameEn = "Football Group 1",
            MaxCapacity = 15,
            MinCapacity = 8,
            Status = TrainingGroupStatus.Active,
        };

        var group2 = new TrainingGroup
        {
            Id = group2Id,
            TenantId = _tenantId,
            OfferingId = _offeringSwimmingId,
            NameEn = "Swimming Group 1",
            MaxCapacity = 10,
            MinCapacity = 5,
            Status = TrainingGroupStatus.Active,
        };

        _groupRepo
            .FindAsync(
                Arg.Any<Expression<Func<TrainingGroup, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TrainingGroup> { group1, group2 });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var group1Members = Enumerable
            .Range(0, 12)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group1Id,
                StartDate = today.AddDays(-5),
                EndDate = today.AddDays(45),
                Status = GroupMembershipStatus.Active,
            });

        var group2Members = Enumerable
            .Range(0, 10)
            .Select(_ => new GroupMembership
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                GroupId = group2Id,
                StartDate = today.AddDays(-5),
                EndDate = today.AddDays(45),
                Status = GroupMembershipStatus.Active,
            });

        _membershipRepo
            .FindAsync(
                Arg.Any<Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(group1Members.Concat(group2Members).ToList());

        _trialRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial>());

        var allAthletes = athletePool
            .Select(id => new AcademyAthlete
            {
                Id = id,
                TenantId = _tenantId,
                PrimaryBranchId = _branchId,
                FirstNameEn = $"Athlete-{id.ToString()[..4]}",
            })
            .ToList();

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(allAthletes);

        var handler = new GetAcademyOperationalMetricsQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _seasonRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            _athleteRepo,
            _mediator,
            _currentUser,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            _sessionRepo,
            _attendanceRepo
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyOperationalMetricsQuery(),
            CancellationToken.None
        );

        // Assert: Full reconciliation
        result.IsSuccess.Should().BeTrue();
        var m = result.Value;

        // Active enrollments must exactly equal active group memberships
        m.ActiveEnrollmentsCount.Should().Be(22);
        m.GroupCapacityUtilization.TotalActiveMembers.Should().Be(22);

        // Total unique active athletes must be 20 due to 2 multi-sport participants
        m.TotalUniqueAthletes.Should().Be(20);
        m.MultiSportAthletesCount.Should().Be(2);

        // Capacity utilization across groups: (12 + 10) / (15 + 10) = 22 / 25 = 88.0%
        m.GroupCapacityUtilization.TotalCapacity.Should().Be(25);
        m.GroupCapacityUtilization.AverageFillRatePercent.Should().Be(88.0m);
    }
}
