using System;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SportsCore.Application.Contracts;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Services;
using Xunit;

namespace SportsCore.Application.Tests.TenantIsolation;

/// <summary>
/// Real PostgreSQL multi-tenant isolation tests using existing UAT tenant records
/// from the live acceptance database. Validates positive tenant access and negative
/// IDOR / cross-tenant boundary enforcement in SportsCoreContract.
/// </summary>
public sealed class SportsCoreTenantIsolationPostgreSqlTests
{
    private const string ConnectionString = "Host=127.0.0.1;Port=55437;Database=scripe_academy_acceptance_s0_s8;Username=postgres;Password=postgres";

    // Authorized UAT Tenant A: Al Hilal SFC Academy
    public static readonly Guid TenantAId = Guid.Parse("20f9b1d7-8b80-45dd-af04-1a367a4a2813");
    // Authorized UAT Tenant B: Codex QA Tenant B
    public static readonly Guid TenantBId = Guid.Parse("c0c76b9d-6e7f-440c-9778-b6e6d1b4b28c");

    // Real existing records
    public static readonly Guid TenantA_AthleteProfileId = Guid.Parse("ed75354b-158d-47c6-a1f5-ce093d42d7ff");
    public static readonly Guid TenantA_FootballSportId = Guid.Parse("7ef8a28e-9adf-4135-a27f-354720ba0bdc");

    public static readonly Guid TenantB_StaffMemberId = Guid.Parse("a330f1b5-717c-482e-8720-6e382fafdf87");
    public static readonly Guid TenantA_StaffMemberId = Guid.Parse("d4c245f4-29d1-43bc-9f92-f06f742d0b47");

    private static PostgreSqlSportsCoreDbContext CreateDbContext(ICurrentUser? currentUser = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlSportsCoreDbContext>()
            .UseNpgsql(ConnectionString);

        var dbOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = ConnectionString,
            Schema = "sportscore"
        };

        return new PostgreSqlSportsCoreDbContext(optionsBuilder.Options, dbOptions, currentUser);
    }

    [Fact]
    public async Task Positive_TenantA_CanReadOwnAthleteParticipations()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantAId);

        await using var db = CreateDbContext(currentUser);
        var contract = new SportsCoreContract(db, currentUser);

        // Read participations for Tenant A athlete under Tenant A
        var participations = await contract.GetAthleteParticipationsAsync(TenantA_AthleteProfileId, TenantAId);

        participations.Should().NotBeNull();
        participations.Should().NotBeEmpty("Tenant A has real existing participation records in UAT database");
        participations.All(p => p.AthleteProfileId == TenantA_AthleteProfileId).Should().BeTrue();
    }

    [Fact]
    public async Task Positive_TenantB_CanReadOwnCoachProfile()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantBId);

        await using var db = CreateDbContext(currentUser);
        var contract = new SportsCoreContract(db, currentUser);

        // Read coach profile for Tenant B staff under Tenant B
        var coaches = await contract.GetCoachProfilesAsync(TenantB_StaffMemberId, TenantBId);

        coaches.Should().NotBeNull();
        coaches.Should().NotBeEmpty("Tenant B has a real existing coach profile in UAT database");
        coaches.All(c => c.TenantId == TenantBId).Should().BeTrue();
        coaches.All(c => c.StaffMemberId == TenantB_StaffMemberId).Should().BeTrue();
    }

    [Fact]
    public async Task Negative_TenantB_CannotRead_TenantA_AthleteParticipations_IDOR()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantBId); // Attacker / Foreign Tenant B

        await using var db = CreateDbContext(currentUser);
        var contract = new SportsCoreContract(db, currentUser);

        // Tenant B requests athlete participations of Tenant A's athlete
        var participationsWithExplicitTenant = await contract.GetAthleteParticipationsAsync(TenantA_AthleteProfileId, TenantBId);
        participationsWithExplicitTenant.Should().BeEmpty("Cross-tenant reading must return empty list (strict IDOR defense)");

        // Parameterless call delegates to Tenant B's ambient context
        var participationsAmbient = await contract.GetAthleteParticipationsAsync(TenantA_AthleteProfileId);
        participationsAmbient.Should().BeEmpty("Ambient Tenant B context must not leak Tenant A participation records");
    }

    [Fact]
    public async Task Negative_TenantA_CannotRead_TenantB_CoachProfile_IDOR()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantAId); // Tenant A

        await using var db = CreateDbContext(currentUser);
        var contract = new SportsCoreContract(db, currentUser);

        // Tenant A attempts to read Tenant B's coach profile
        var coachesWithExplicitTenant = await contract.GetCoachProfilesAsync(TenantB_StaffMemberId, TenantAId);
        coachesWithExplicitTenant.Should().BeEmpty("Tenant A must not be able to read Tenant B's coach profile");

        // Ambient Tenant A call
        var coachesAmbient = await contract.GetCoachProfilesAsync(TenantB_StaffMemberId);
        coachesAmbient.Should().BeEmpty("Ambient Tenant A context must not leak Tenant B coach records");
    }

    [Fact]
    public async Task Negative_TenantB_CannotAddParticipation_ToTenantA_AthleteProfile()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantBId);

        await using var db = CreateDbContext(currentUser);
        var contract = new SportsCoreContract(db, currentUser);

        // Tenant B attempts to mutate Tenant A's athlete by attaching a participation under Tenant B
        Func<Task> act = async () =>
        {
            await contract.AddSportParticipationAsync(
                TenantBId,
                TenantA_AthleteProfileId,
                TenantA_FootballSportId,
                null,
                "Intermediate",
                DateOnly.FromDateTime(DateTime.UtcNow));
        };

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{TenantA_AthleteProfileId}*");

        // Verify database state: no participation was created for Tenant B pointing to Tenant A's athlete
        var count = await db.AthleteSportParticipations
            .IgnoreQueryFilters()
            .CountAsync(p => p.TenantId == TenantBId && p.AthleteProfileId == TenantA_AthleteProfileId);

        count.Should().Be(0, "Cross-tenant mutation must fail closed and leave zero database footprint");
    }

    [Fact]
    public async Task ActiveCoachesBySport_EnforcesTenantBoundary()
    {
        var currentUserA = Substitute.For<ICurrentUser>();
        currentUserA.TenantId.Returns(TenantAId);

        await using var dbA = CreateDbContext(currentUserA);
        var contractA = new SportsCoreContract(dbA, currentUserA);

        var coachesA = await contractA.GetActiveCoachesBySportAsync(TenantAId, TenantA_FootballSportId);
        coachesA.Should().NotBeEmpty();
        coachesA.All(c => c.TenantId == TenantAId).Should().BeTrue();

        var coachesB = await contractA.GetActiveCoachesBySportAsync(TenantBId, TenantA_FootballSportId);
        coachesB.All(c => c.TenantId == TenantBId).Should().BeTrue();

        // Ensure coach lists between the two tenants do not intersect
        var coachIdsA = coachesA.Select(c => c.Id).ToHashSet();
        var coachIdsB = coachesB.Select(c => c.Id).ToHashSet();
        coachIdsA.Overlaps(coachIdsB).Should().BeFalse("Tenant A and Tenant B must have isolated coach records");
    }
}
