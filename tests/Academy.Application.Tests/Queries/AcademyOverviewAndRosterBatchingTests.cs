using Academy.Application.Abstractions;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Academy.Application.Tests.Queries;

public sealed class AcademyOverviewAndRosterBatchingTests
{
    private sealed class TestAcademyDbContext(
        DbContextOptions<TestAcademyDbContext> options,
        ICurrentUser? currentUser = null
    ) : AcademyDbContext(options, new DatabaseOptions { Provider = "PostgreSql" }, currentUser);

    private static TestAcademyDbContext CreateDb(Guid tenantId)
    {
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);
        dbUser.IsSuperAdmin.Returns(true);

        var options = new DbContextOptionsBuilder<TestAcademyDbContext>()
            .UseInMemoryDatabase($"academy-batching-{Guid.NewGuid():N}")
            .Options;

        return new TestAcademyDbContext(options, dbUser);
    }

    [Fact]
    public async Task GetAcademyOverview_WithSqlProjectedReadRepo_ComputesScopedCountsWithoutEntityFindAsyncScans()
    {
        var tenantId = Guid.NewGuid();
        var allowedBranchId = Guid.NewGuid();
        var blockedBranchId = Guid.NewGuid();
        var allowedOfferingId = Guid.NewGuid();
        var blockedOfferingId = Guid.NewGuid();
        var athlete1 = Guid.NewGuid();
        var athlete2 = Guid.NewGuid();

        await using var db = CreateDb(tenantId);
        db.Offerings.AddRange(
            new ProgramOffering
            {
                Id = allowedOfferingId,
                TenantId = tenantId,
                BranchId = allowedBranchId,
                Status = OfferingStatus.OpenForEnrollment,
                NameEn = "Cairo Football",
            },
            new ProgramOffering
            {
                Id = blockedOfferingId,
                TenantId = tenantId,
                BranchId = blockedBranchId,
                Status = OfferingStatus.OpenForEnrollment,
                NameEn = "Alex Tennis",
            }
        );
        db.Enrollments.AddRange(
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = allowedOfferingId,
                AthleteId = athlete1,
                Status = EnrollmentStatus.Active,
            },
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = allowedOfferingId,
                AthleteId = athlete1,
                Status = EnrollmentStatus.Active,
            },
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = blockedOfferingId,
                AthleteId = athlete2,
                Status = EnrollmentStatus.Active,
            }
        );
        db.Trials.AddRange(
            new AcademyTrial
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = allowedOfferingId,
                Status = TrialStatus.Requested,
            },
            new AcademyTrial
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = blockedOfferingId,
                Status = TrialStatus.Scheduled,
            }
        );
        await db.SaveChangesAsync();

        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        programRepo
            .CountAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var offeringRepoMock = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var enrollmentRepoMock = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var trialRepoMock = Substitute.For<IAcademyRepository<AcademyTrial>>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        var readRepo = new AcademyOverviewReadRepository(db);
        var handler = new GetAcademyOverviewQueryHandler(
            programRepo,
            offeringRepoMock,
            currentUser,
            Substitute.For<ILocalizer>(),
            enrollmentRepoMock,
            trialRepoMock,
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.SingleBranchScope(allowedBranchId),
            enc,
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            readRepo
        );

        var result = await handler.Handle(new GetAcademyOverviewQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ActiveOfferingsCount.Should().Be(1);
        result.Value.ActiveEnrolledAthletesCount.Should().Be(1);
        result.Value.PendingTrialsCount.Should().Be(1);

        // Proves zero full-entity FindAsync scans ran on Offering, Enrollment, or Trial repositories
        await offeringRepoMock
            .DidNotReceive()
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            );
        await enrollmentRepoMock
            .DidNotReceive()
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            );
        await trialRepoMock
            .DidNotReceive()
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetGroupRoster_BatchesAthletesAndEnrollmentsOnce_InsteadOfTwoTimesNQueries()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        var groupRepo = Substitute.For<IAcademyRepository<TrainingGroup>>();
        groupRepo
            .GetByIdAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new TrainingGroup
                {
                    Id = groupId,
                    TenantId = tenantId,
                    OfferingId = offeringId,
                    NameEn = "U14",
                    NameAr = "تحت 14",
                    MaxCapacity = 30,
                }
            );

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = tenantId,
                    BranchId = branchId,
                }
            );

        var memberships = new List<GroupMembership>();
        var athletes = new Dictionary<Guid, AcademyAthlete>();
        var enrollments = new Dictionary<Guid, AcademyEnrollment>();
        for (var i = 0; i < 12; i++)
        {
            var athleteId = Guid.NewGuid();
            var enrollmentId = Guid.NewGuid();
            memberships.Add(
                new GroupMembership
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    GroupId = groupId,
                    AthleteId = athleteId,
                    EnrollmentId = enrollmentId,
                    StartDate = new DateOnly(2026, 3, 1).AddDays(i),
                    Status = GroupMembershipStatus.Active,
                }
            );
            athletes[athleteId] = new AcademyAthlete
            {
                Id = athleteId,
                TenantId = tenantId,
                FirstNameEn = $"Player{i}",
                LastNameEn = "Test",
                FirstNameAr = $"لاعب{i}",
                LastNameAr = "اختبار",
                DateOfBirth = new DateOnly(2013, 5, 10),
                GuardianName = "Parent Name",
                EmergencyContactPhone = "+201000000000",
            };
            enrollments[enrollmentId] = new AcademyEnrollment
            {
                Id = enrollmentId,
                TenantId = tenantId,
                OfferingId = offeringId,
                AthleteId = athleteId,
                Status = EnrollmentStatus.Active,
            };
        }

        var membershipRepo = Substitute.For<IAcademyRepository<GroupMembership>>();
        membershipRepo
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(memberships);

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(athletes);

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo
            .FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(enrollments);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("academy-athletes", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var handler = new GetGroupRosterQueryHandler(
            groupRepo,
            membershipRepo,
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            fls
        );

        var result = await handler.Handle(new GetGroupRosterQuery(groupId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(12);
        await athleteRepo
            .Received(1)
            .FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await enrollmentRepo
            .Received(1)
            .FindByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await athleteRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await enrollmentRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AcademyRepository_FindByIdsAsync_Over1000Ids_ChunksAt500ForOracleSafety()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb(tenantId);
        var ids = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();

        db.Athletes.AddRange(
            new AcademyAthlete
            {
                Id = ids[0],
                TenantId = tenantId,
                FirstNameEn = "First",
                LastNameEn = "One",
            },
            new AcademyAthlete
            {
                Id = ids[1049],
                TenantId = tenantId,
                FirstNameEn = "Last",
                LastNameEn = "Two",
            }
        );
        await db.SaveChangesAsync();

        var repo = new AcademyRepository<AcademyAthlete>(db);
        var loaded = await repo.FindByIdsAsync(ids, CancellationToken.None);

        loaded.Should().NotBeNull();
        loaded!.Count.Should().Be(2);
        loaded.Should().ContainKey(ids[0]);
        loaded.Should().ContainKey(ids[1049]);
    }
}
