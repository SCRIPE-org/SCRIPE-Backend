using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SportsCore.Application.Queries;
using SportsCore.Domain.Entities;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence.Seeding;
using SportsCore.Infrastructure.Providers;
using SportsCore.Infrastructure.Services;

namespace SportsCore.Application.Tests;

public class SportsCoreTests
{
    private readonly ISportsCoreContract _contract = Substitute.For<ISportsCoreContract>();

    [Fact]
    public async Task GetSportsQuery_ReturnsActiveSports_AndRequiresSportsCoreFeature()
    {
        IReadOnlyList<SportDto> sports = new List<SportDto>
        {
            new(
                SportsCoreModuleSeeder.FootballId,
                "FOOTBALL",
                "Football",
                "كرة القدم",
                "Soccer",
                "كرة القدم",
                true
            ),
            new(
                SportsCoreModuleSeeder.BasketballId,
                "BASKETBALL",
                "Basketball",
                "كرة السلة",
                "Basketball",
                "كرة السلة",
                true
            ),
        };

        _contract
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<SportDto>>.Success(sports));

        var query = new GetSportsQuery();
        query.RequiredFeatureName.Should().Be("SportsCore.Enabled");

        var handler = new GetSportsQueryHandler(_contract);
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Code.Should().Be("FOOTBALL");
    }

    [Fact]
    public async Task GetDisciplinesBySportQuery_ReturnsDisciplinesForSport_AndRequiresSportsCoreFeature()
    {
        var sportId = SportsCoreModuleSeeder.FootballId;
        IReadOnlyList<DisciplineDto> disciplines = new List<DisciplineDto>
        {
            new(
                Guid.NewGuid(),
                sportId,
                "11-A-SIDE",
                "11-a-side Football",
                "كرة القدم 11 ضد 11",
                null,
                null,
                true
            ),
            new(Guid.NewGuid(), sportId, "FUTSAL", "Futsal", "كرة الصالات", null, null, true),
        };

        _contract
            .GetDisciplinesBySportAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<DisciplineDto>>.Success(disciplines));

        var query = new GetDisciplinesBySportQuery(sportId);
        query.RequiredFeatureName.Should().Be("SportsCore.Enabled");

        var handler = new GetDisciplinesBySportQueryHandler(_contract);
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Code.Should().Be("11-A-SIDE");
    }

    [Fact]
    public async Task GetSportByIdQuery_ReturnsNotFound_WhenMissing()
    {
        var sportId = Guid.NewGuid();
        _contract
            .GetSportByIdAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result.Success<SportDto?>(null));

        var query = new GetSportByIdQuery(sportId);
        query.RequiredFeatureName.Should().Be("SportsCore.Enabled");

        var handler = new GetSportByIdQueryHandler(_contract);
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public void CanonicalSeeder_ContainsRequiredMultiSportTaxonomy_WithFreshInstances()
    {
        var sports1 = SportsCoreModuleSeeder.CreateCanonicalSports();
        var sports2 = SportsCoreModuleSeeder.CreateCanonicalSports();

        sports1.Should().HaveCount(10);
        ReferenceEquals(sports1[0], sports2[0]).Should().BeFalse();

        var codes = sports1.Select(s => s.Code).ToList();
        codes
            .Should()
            .Contain([
                "FOOTBALL",
                "SWIMMING",
                "BASKETBALL",
                "TENNIS",
                "MARTIAL_ARTS",
                "PADEL",
                "BADMINTON",
                "TABLE_TENNIS",
                "HANDBALL",
                "SQUASH",
            ]);

        var disciplines = SportsCoreModuleSeeder.CreateCanonicalDisciplines();
        disciplines.Should().NotBeEmpty();
        disciplines.Should().Contain(d => d.Code == "11-A-SIDE");
        disciplines.Should().Contain(d => d.Code == "LEARN_TO_SWIM");
        disciplines.Should().Contain(d => d.Code == "BADMINTON_SINGLES");
        disciplines.Should().Contain(d => d.Code == "SQUASH_SINGLES");
    }

    [Fact]
    public void Providers_AndEntityCatalog_DeclareExpectedSportsCoreMetadata()
    {
        var permProvider = new SportsCorePermissionProvider();
        permProvider.ModuleName.Should().Be("SportsCore");
        var perms = permProvider.GetPermissions();
        perms
            .Select(p => p.Code)
            .Should()
            .BeEquivalentTo(["sports-core.sports.view", "sports-core.sports.manage"]);
        perms
            .Should()
            .OnlyContain(p =>
                p.RequiredModule == "SportsCore" && p.RequiredFeature == "SportsCore.Enabled"
            );

        var featureProvider = new SportsCoreFeatureProvider();
        featureProvider.ModuleName.Should().Be("SportsCore");
        featureProvider
            .GetFeatures()
            .Should()
            .ContainSingle(f => f.Key == "SportsCore.Enabled" && f.DefaultValue == "true");

        var registry = new EntityTypeRegistry();
        new SportsCoreEntityTypeCatalog().Register(registry);
        registry.IsRegistered("sports-core.sport").Should().BeTrue();
        registry.IsRegistered("sports-core.discipline").Should().BeTrue();
        registry.Get("sports-core.sport")!.HasFrontendScreen.Should().BeFalse();
        registry.Get("sports-core.discipline")!.HasFrontendScreen.Should().BeFalse();
    }

    [Fact]
    public async Task SportsCoreContract_FiltersDeletedRows_RejectsDuplicateCoach_AndProjectsPublicSports()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<TestSportsCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new TestSportsCoreDbContext(
            options,
            new DatabaseOptions { Provider = "Sqlite", Schema = string.Empty },
            user
        );
        await context.Database.EnsureCreatedAsync();

        // Seed twice to verify idempotency
        await SportsCoreModuleSeeder.SeedCanonicalTaxonomyAsync(context);
        await SportsCoreModuleSeeder.SeedCanonicalTaxonomyAsync(context);
        (await context.Sports.CountAsync()).Should().Be(10);

        // Add a soft-deleted sport to confirm !IsDeleted filtering
        var deletedSportId = Guid.NewGuid();
        context.Sports.Add(
            new Sport
            {
                Id = deletedSportId,
                Code = "SOFT_DELETED",
                NameEn = "Deleted Sport",
                NameAr = "محذوفة",
                IsActive = true,
                IsDeleted = true,
                CreatedAt = DateTime.UtcNow,
            }
        );
        await context.SaveChangesAsync();

        var contract = new SportsCoreContract(context, user);

        var activeSports = await contract.GetActiveSportsAsync();
        activeSports.IsSuccess.Should().BeTrue();
        activeSports.Value.Should().HaveCount(10);
        activeSports.Value.Should().NotContain(s => s.Id == deletedSportId);

        var deletedLookup = await contract.GetSportByIdAsync(deletedSportId);
        deletedLookup.IsSuccess.Should().BeTrue();
        deletedLookup.Value.Should().BeNull();

        // Coach duplicate active check
        var staffId = Guid.NewGuid();
        var firstCoach = await contract.RegisterCoachProfileAsync(
            tenantId,
            staffId,
            SportsCoreModuleSeeder.FootballId,
            null,
            "UEFA A",
            "LIC-001",
            DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))
        );
        firstCoach.IsSuccess.Should().BeTrue();

        var duplicateCoach = await contract.RegisterCoachProfileAsync(
            tenantId,
            staffId,
            SportsCoreModuleSeeder.FootballId,
            null,
            "UEFA A",
            "LIC-002",
            DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))
        );
        duplicateCoach.IsFailure.Should().BeTrue();
        duplicateCoach.Error.Type.Should().Be(ErrorType.Conflict);

        // Athlete profile + public non-PII sport projection (works even with unauthenticated contract!)
        var contactId = Guid.NewGuid();
        var profile = await contract.GetOrCreateAthleteProfileAsync(tenantId, contactId);
        profile.IsSuccess.Should().BeTrue();

        var futsalId = Guid.Parse("11111111-bbbb-1111-1111-111111111111");
        var part = await contract.AddSportParticipationAsync(
            tenantId,
            profile.Value.Id,
            SportsCoreModuleSeeder.FootballId,
            futsalId,
            "Intermediate",
            DateOnly.FromDateTime(DateTime.UtcNow)
        );
        part.IsSuccess.Should().BeTrue();

        var anonymousContract = new SportsCoreContract(context, currentUser: null);
        var publicSports = await anonymousContract.GetPublicAthleteSportsAsync(
            tenantId,
            profile.Value.Id
        );
        publicSports.IsSuccess.Should().BeTrue();
        publicSports.Value.Should().ContainSingle();
        publicSports.Value[0].SportNameEn.Should().Be("Football (Soccer)");
        publicSports.Value[0].DisciplineNameEn.Should().Be("Futsal / Indoor");
    }

    private sealed class TestSportsCoreDbContext : SportsCoreDbContext
    {
        public TestSportsCoreDbContext(
            DbContextOptions<TestSportsCoreDbContext> options,
            DatabaseOptions databaseOptions,
            ICurrentUser? currentUser = null
        )
            : base(options, databaseOptions, currentUser) { }

        protected override string? Schema => null;
    }
}
