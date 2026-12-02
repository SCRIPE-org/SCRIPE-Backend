using System.Net;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Services;
using Xunit;

namespace SportsCore.Application.Tests.TenantIsolation;

/// <summary>
/// Opt-in PostgreSQL isolation coverage. The fixture accepts only a loopback scratch
/// database, creates unique records, and removes only those records after the test.
/// </summary>
public sealed class SportsCoreTenantIsolationPostgreSqlTests
{
    public const string ConnectionVariable = "SCRIPE_SPORTSCORE_POSTGRESQL_TEST";

    [SportsCorePostgreSqlFact]
    public async Task Tenant_owned_reads_and_writes_are_isolated_in_postgresql()
    {
        var connectionString = GetApprovedConnectionString();
        var data = TestData.Create();

        await EnsureDatabaseReadyAsync(connectionString);

        try
        {
            await SeedAsync(connectionString, data);

            var tenantAUser = CreateAuthenticatedUser(data.TenantAId);
            await using var tenantAContext = CreateDbContext(connectionString, tenantAUser);
            var tenantAContract = new SportsCoreContract(tenantAContext, tenantAUser);

            var ownParticipations = await tenantAContract.GetAthleteParticipationsAsync(
                data.AthleteProfileId,
                data.TenantAId
            );
            ownParticipations.IsSuccess.Should().BeTrue();
            ownParticipations.Value.Should().ContainSingle();
            ownParticipations.Value.Single().AthleteProfileId.Should().Be(data.AthleteProfileId);

            var ownCoaches = await tenantAContract.GetCoachProfilesAsync(
                data.StaffMemberId,
                data.TenantAId
            );
            ownCoaches.IsSuccess.Should().BeTrue();
            ownCoaches.Value.Should().ContainSingle();
            ownCoaches.Value.Single().TenantId.Should().Be(data.TenantAId);

            var activeCoaches = await tenantAContract.GetActiveCoachesBySportAsync(
                data.TenantAId,
                data.SportId
            );
            activeCoaches.IsSuccess.Should().BeTrue();
            activeCoaches.Value.Should().ContainSingle();
            activeCoaches.Value.Single().Id.Should().Be(data.CoachProfileId);

            var tenantBUser = CreateAuthenticatedUser(data.TenantBId);
            await using var tenantBContext = CreateDbContext(connectionString, tenantBUser);
            var tenantBContract = new SportsCoreContract(tenantBContext, tenantBUser);

            var foreignAthleteRows = await tenantBContract.GetAthleteParticipationsAsync(
                data.AthleteProfileId,
                data.TenantBId
            );
            foreignAthleteRows.IsSuccess.Should().BeTrue();
            foreignAthleteRows.Value.Should().BeEmpty();

            var foreignCoachRows = await tenantBContract.GetCoachProfilesAsync(
                data.StaffMemberId,
                data.TenantBId
            );
            foreignCoachRows.IsSuccess.Should().BeTrue();
            foreignCoachRows.Value.Should().BeEmpty();

            var explicitForeignRead = await tenantBContract.GetAthleteParticipationsAsync(
                data.AthleteProfileId,
                data.TenantAId
            );
            explicitForeignRead.IsFailure.Should().BeTrue();
            explicitForeignRead.Error.Type.Should().Be(ErrorType.Unauthorized);

            var explicitForeignCoachRead = await tenantAContract.GetActiveCoachesBySportAsync(
                data.TenantBId,
                data.SportId
            );
            explicitForeignCoachRead.IsFailure.Should().BeTrue();
            explicitForeignCoachRead.Error.Type.Should().Be(ErrorType.Unauthorized);

            var crossTenantMutation = await tenantBContract.AddSportParticipationAsync(
                data.TenantBId,
                data.AthleteProfileId,
                data.SportId,
                null,
                "Intermediate",
                DateOnly.FromDateTime(DateTime.UtcNow)
            );
            crossTenantMutation.IsFailure.Should().BeTrue();
            crossTenantMutation.Error.Type.Should().Be(ErrorType.NotFound);

            var foreignWriteCount = await tenantBContext
                .AthleteSportParticipations.IgnoreQueryFilters()
                .CountAsync(row =>
                    row.TenantId == data.TenantBId && row.AthleteProfileId == data.AthleteProfileId
                );
            foreignWriteCount.Should().Be(0);
        }
        finally
        {
            await CleanupAsync(connectionString, data);
        }
    }

    private static async Task EnsureDatabaseReadyAsync(string connectionString)
    {
        await using var context = CreateDbContext(connectionString);
        await context.Database.MigrateAsync();
    }

    private static async Task SeedAsync(string connectionString, TestData data)
    {
        await using var context = CreateDbContext(connectionString);
        using (SeedingScope.Begin())
        {
            context.Sports.Add(
                new Sport
                {
                    Id = data.SportId,
                    Code = data.SportCode,
                    NameEn = "Isolation Test Sport",
                    NameAr = "رياضة اختبار العزل",
                    IsActive = true,
                }
            );
            context.AthleteProfiles.Add(
                new AthleteProfile
                {
                    Id = data.AthleteProfileId,
                    TenantId = data.TenantAId,
                    PartyId = data.PartyId,
                    IsActive = true,
                }
            );
            context.AthleteSportParticipations.Add(
                new AthleteSportParticipation
                {
                    Id = data.ParticipationId,
                    TenantId = data.TenantAId,
                    AthleteProfileId = data.AthleteProfileId,
                    SportId = data.SportId,
                    SkillLevel = "Advanced",
                    JoinedDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    IsActive = true,
                }
            );
            context.CoachSportProfiles.Add(
                new CoachSportProfile
                {
                    Id = data.CoachProfileId,
                    TenantId = data.TenantAId,
                    StaffMemberId = data.StaffMemberId,
                    SportId = data.SportId,
                    QualificationLevel = "Isolation Fixture",
                    IsActive = true,
                }
            );
            await context.SaveChangesAsync();
        }
    }

    private static async Task CleanupAsync(string connectionString, TestData data)
    {
        await using var context = CreateDbContext(connectionString);
        using (SeedingScope.Begin())
        {
            await context
                .AthleteSportParticipations.IgnoreQueryFilters()
                .Where(row =>
                    row.Id == data.ParticipationId
                    || (
                        row.TenantId == data.TenantBId
                        && row.AthleteProfileId == data.AthleteProfileId
                    )
                )
                .ExecuteDeleteAsync();
            await context
                .CoachSportProfiles.IgnoreQueryFilters()
                .Where(row => row.Id == data.CoachProfileId)
                .ExecuteDeleteAsync();
            await context
                .AthleteProfiles.IgnoreQueryFilters()
                .Where(row => row.Id == data.AthleteProfileId)
                .ExecuteDeleteAsync();
            await context
                .Sports.IgnoreQueryFilters()
                .Where(row => row.Id == data.SportId)
                .ExecuteDeleteAsync();
        }
    }

    private static PostgreSqlSportsCoreDbContext CreateDbContext(
        string connectionString,
        ICurrentUser? currentUser = null
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlSportsCoreDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlSportsCoreDbContext).Assembly.GetName().Name
                    )
            )
            .Options;
        var databaseOptions = new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            Schema = "sportscore",
        };
        return new PostgreSqlSportsCoreDbContext(options, databaseOptions, currentUser);
    }

    private static ICurrentUser CreateAuthenticatedUser(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(tenantId);
        return user;
    }

    private static string GetApprovedConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"{ConnectionVariable} is required for this opt-in test."
            );

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var host = parsed.Host;
        var isLoopback =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback)
            throw new InvalidOperationException(
                "SportsCore PostgreSQL tests require a loopback database host."
            );

        var database = parsed.Database ?? string.Empty;
        var approvedName =
            database.StartsWith("SCRIPE_SPORTSCORE_TEST_", StringComparison.OrdinalIgnoreCase)
            || database.StartsWith("SCRIPE_ACADEMY_RC_", StringComparison.OrdinalIgnoreCase);
        if (!approvedName)
            throw new InvalidOperationException(
                "SportsCore PostgreSQL tests require a SCRIPE_SPORTSCORE_TEST_* or SCRIPE_ACADEMY_RC_* scratch database."
            );

        return connectionString;
    }

    private sealed record TestData(
        Guid TenantAId,
        Guid TenantBId,
        Guid SportId,
        string SportCode,
        Guid PartyId,
        Guid AthleteProfileId,
        Guid ParticipationId,
        Guid StaffMemberId,
        Guid CoachProfileId
    )
    {
        public static TestData Create()
        {
            var suffix = Guid.NewGuid().ToString("N");
            return new TestData(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                $"ISO-{suffix}",
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()
            );
        }
    }
}

public sealed class SportsCorePostgreSqlFactAttribute : FactAttribute
{
    public SportsCorePostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    SportsCoreTenantIsolationPostgreSqlTests.ConnectionVariable
                )
            )
        )
        {
            Skip =
                $"Set {SportsCoreTenantIsolationPostgreSqlTests.ConnectionVariable} to a loopback scratch database.";
        }
    }
}
