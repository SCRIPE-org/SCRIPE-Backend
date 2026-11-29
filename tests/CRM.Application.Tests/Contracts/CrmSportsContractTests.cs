using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using CRM.Infrastructure.Services;
using NSubstitute;

namespace CRM.Application.Tests.Contracts;

public sealed class CrmSportsContractTests
{
    [Fact]
    public async Task GetActiveSportsAsync_ShouldDelegateToSportsCoreContract()
    {
        var sportsCore = Substitute.For<ISportsCoreContract>();
        IReadOnlyList<SportDto> expected =
        [
            new SportDto(
                Guid.NewGuid(),
                "FOOTBALL",
                "Football",
                "كرة القدم",
                null,
                null,
                true
            ),
        ];
        sportsCore
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<SportDto>>.Success(expected));

        var sut = new CrmSportsContract(sportsCore);
        var result = await sut.GetActiveSportsAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("FOOTBALL", result.Value[0].Code);
        await sportsCore.Received(1).GetActiveSportsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IsSportValidAsync_AndProfileAndParticipations_ShouldDelegateCleanly()
    {
        var tenantId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        var sportsCore = Substitute.For<ISportsCoreContract>();
        sportsCore
            .IsSportValidAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(true));
        sportsCore
            .GetOrCreateAthleteProfileAsync(tenantId, partyId, Arg.Any<CancellationToken>())
            .Returns(
                Result<AthleteProfileDto>.Success(
                    new AthleteProfileDto(profileId, partyId, tenantId, true, [])
                )
            );
        sportsCore
            .GetAthleteParticipationsAsync(profileId, tenantId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                    [
                        new AthleteSportParticipationDto(
                            Guid.NewGuid(),
                            profileId,
                            sportId,
                            "Padel",
                            "بادل",
                            null,
                            null,
                            null,
                            "Intermediate",
                            new DateOnly(2026, 9, 1),
                            true
                        ),
                    ]
                )
            );

        var sut = new CrmSportsContract(sportsCore);

        var validRes = await sut.IsSportValidAsync(sportId, CancellationToken.None);
        var profileRes = await sut.GetOrCreateAthleteProfileAsync(
            tenantId,
            partyId,
            CancellationToken.None
        );
        var partRes = await sut.GetAthleteParticipationsAsync(
            profileId,
            tenantId,
            CancellationToken.None
        );

        Assert.True(validRes.IsSuccess && validRes.Value);
        Assert.True(profileRes.IsSuccess && profileRes.Value.Id == profileId);
        Assert.True(partRes.IsSuccess && partRes.Value.Count == 1);
    }
}
