using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Services;

namespace SportsCore.Application.Tests.TenantIsolation;

public sealed class SportsCoreContractTenantGuardTests
{
    private static ICurrentUser CreateAuthenticatedUser(Guid tenantId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(tenantId);
        return user;
    }

    private static SportsCoreContract CreateContract(ICurrentUser? user)
    {
        // The denied operation must return Result.Failure before opening a database connection.
        var options = new DbContextOptionsBuilder<PostgreSqlSportsCoreDbContext>()
            .UseNpgsql(
                "Host=127.0.0.1;Database=SCRIPE_SPORTSCORE_GUARD_TEST;Username=guard;Timeout=1"
            )
            .Options;
        var context = new PostgreSqlSportsCoreDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "sportscore" },
            user
        );
        return new SportsCoreContract(context, user);
    }

    [Fact]
    public async Task ForeignTenantCannotCreateAthleteProfile()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.GetOrCreateAthleteProfileAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task MissingTenantContextCannotRegisterCoachProfile()
    {
        var contract = CreateContract(null);

        var result = await contract.RegisterCoachProfileAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            null,
            null
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ForeignTenantCannotAddParticipationToOwnProfile()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.AddSportParticipationAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            "Beginner",
            DateOnly.FromDateTime(DateTime.UtcNow)
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ForeignTenantCannotEndParticipation()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.EndSportParticipationAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ForeignTenantCannotReadAthleteParticipations()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.GetAthleteParticipationsAsync(Guid.NewGuid(), Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task MissingTenantContextCannotReadCoachProfiles()
    {
        var contract = CreateContract(null);

        var result = await contract.GetCoachProfilesAsync(Guid.NewGuid(), tenantId: null);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ForeignTenantCannotReadActiveCoaches()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.GetActiveCoachesBySportAsync(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ForeignTenantCannotCheckCoachQualification()
    {
        var user = CreateAuthenticatedUser(Guid.NewGuid());
        var contract = CreateContract(user);

        var result = await contract.IsCoachQualifiedForSportAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }
}
