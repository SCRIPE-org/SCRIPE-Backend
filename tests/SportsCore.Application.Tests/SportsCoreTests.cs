using AstraFlow.Assertions;
using NSubstitute;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;
using SportsCore.Application.Queries;
using SportsCore.Infrastructure.Persistence.Seeding;

namespace SportsCore.Application.Tests;

public class SportsCoreTests
{
    private readonly ISportsCoreContract _contract = Substitute.For<ISportsCoreContract>();

    [Fact]
    public async Task GetSportsQuery_ReturnsActiveSports()
    {
        var sports = new List<SportDto>
        {
            new(SportsCoreDevDataSeeder.FootballId, "FOOTBALL", "Football", "كرة القدم", "Soccer", "كرة القدم", true),
            new(SportsCoreDevDataSeeder.BasketballId, "BASKETBALL", "Basketball", "كرة السلة", "Basketball", "كرة السلة", true),
        };

        _contract.GetActiveSportsAsync(Arg.Any<CancellationToken>()).Returns(sports);

        var handler = new GetSportsQueryHandler(_contract);
        var result = await handler.Handle(new GetSportsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Code.Should().Be("FOOTBALL");
    }

    [Fact]
    public async Task GetDisciplinesBySportQuery_ReturnsDisciplinesForSport()
    {
        var sportId = SportsCoreDevDataSeeder.FootballId;
        var disciplines = new List<DisciplineDto>
        {
            new(Guid.NewGuid(), sportId, "11-A-SIDE", "11-a-side Football", "كرة القدم 11 ضد 11", null, null, true),
            new(Guid.NewGuid(), sportId, "FUTSAL", "Futsal", "كرة الصالات", null, null, true),
        };

        _contract.GetDisciplinesBySportAsync(sportId, Arg.Any<CancellationToken>()).Returns(disciplines);

        var handler = new GetDisciplinesBySportQueryHandler(_contract);
        var result = await handler.Handle(new GetDisciplinesBySportQuery(sportId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Code.Should().Be("11-A-SIDE");
    }

    [Fact]
    public void CanonicalSeeder_ContainsRequiredMultiSportTaxonomy()
    {
        var sports = SportsCoreDevDataSeeder.CanonicalSports;
        sports.Should().NotBeEmpty();

        var codes = sports.Select(s => s.Code).ToList();
        codes.Should().Contain("FOOTBALL");
        codes.Should().Contain("SWIMMING");
        codes.Should().Contain("BASKETBALL");
        codes.Should().Contain("TENNIS");
        codes.Should().Contain("MARTIAL_ARTS");
        codes.Should().Contain("PADEL");

        var disciplines = SportsCoreDevDataSeeder.CanonicalDisciplines;
        disciplines.Should().NotBeEmpty();
        disciplines.Should().Contain(d => d.Code == "11-A-SIDE");
        disciplines.Should().Contain(d => d.Code == "LEARN_TO_SWIM");
    }
}
