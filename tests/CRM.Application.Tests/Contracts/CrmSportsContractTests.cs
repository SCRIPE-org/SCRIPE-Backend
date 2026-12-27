using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Infrastructure.Services;
using NSubstitute;

namespace CRM.Application.Tests.Contracts;

public sealed class CrmSportsContractTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task GetActiveSportsAsync_ShouldDelegateToSportsCoreContract()
    {
        var sportsCore = Substitute.For<ISportsCoreContract>();
        IReadOnlyList<SportDto> expected =
        [
            new SportDto(Guid.NewGuid(), "FOOTBALL", "Football", "كرة القدم", null, null, true),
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
        var canonicalContactId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        var sportsCore = Substitute.For<ISportsCoreContract>();
        sportsCore
            .IsSportValidAsync(sportId, Arg.Any<CancellationToken>())
            .Returns(Result<bool>.Success(true));
        sportsCore
            .GetOrCreateAthleteProfileAsync(tenantId, canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                Result<AthleteProfileDto>.Success(
                    new AthleteProfileDto(profileId, canonicalContactId, tenantId, true, [])
                )
            );
        sportsCore
            .GetAthleteParticipationsAsync(profileId, tenantId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>([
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
                ])
            );

        var sut = new CrmSportsContract(sportsCore);

        var validRes = await sut.IsSportValidAsync(sportId, CancellationToken.None);
        var profileRes = await sut.GetOrCreateAthleteProfileAsync(
            tenantId,
            canonicalContactId,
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

    [Fact]
    public async Task SportsOperations_WhenSportsCoreNotRegistered_ShouldFailClosedWithLocalizedForbiddenError()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TenantId);

        var localizer = Substitute.For<ILocalizer>();
        localizer["crm.sportsCapabilityDisabled"].Returns("Sports capabilities disabled.");

        var capabilities = Substitute.For<ICommercialCapabilityResolver>();
        capabilities
            .ResolveAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(CreateCapabilities(TenantId, deployed: false, enabled: false));

        var sut = new CrmSportsContract(
            sportsCoreContract: null,
            capabilityResolver: capabilities,
            currentUser: currentUser,
            localizer: localizer
        );

        var sportsRes = await sut.GetActiveSportsAsync();
        var validRes = await sut.IsSportValidAsync(Guid.NewGuid());
        var profileRes = await sut.GetOrCreateAthleteProfileAsync(TenantId, Guid.NewGuid());
        var partRes = await sut.GetAthleteParticipationsAsync(Guid.NewGuid(), TenantId);

        AssertDisabledForbidden(sportsRes, "Sports capabilities disabled.");
        AssertDisabledForbidden(validRes, "Sports capabilities disabled.");
        AssertDisabledForbidden(profileRes, "Sports capabilities disabled.");
        AssertDisabledForbidden(partRes, "Sports capabilities disabled.");
    }

    [Fact]
    public async Task SportsOperations_WhenSportsCoreFeatureDisabled_ShouldReturnForbiddenAndNeverInvokeSportsCore()
    {
        var sportsCore = Substitute.For<ISportsCoreContract>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TenantId);

        var capabilities = Substitute.For<ICommercialCapabilityResolver>();
        capabilities
            .ResolveAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(CreateCapabilities(TenantId, deployed: true, enabled: false));

        var sut = new CrmSportsContract(sportsCore, capabilities, currentUser, localizer: null);

        var sportsRes = await sut.GetActiveSportsAsync();
        var validRes = await sut.IsSportValidAsync(Guid.NewGuid());
        var profileRes = await sut.GetOrCreateAthleteProfileAsync(TenantId, Guid.NewGuid());
        var partRes = await sut.GetAthleteParticipationsAsync(Guid.NewGuid(), TenantId);

        AssertDisabledForbidden(sportsRes);
        AssertDisabledForbidden(validRes);
        AssertDisabledForbidden(profileRes);
        AssertDisabledForbidden(partRes);

        await sportsCore.DidNotReceiveWithAnyArgs().GetActiveSportsAsync(default);
        await sportsCore.DidNotReceiveWithAnyArgs().IsSportValidAsync(default, default);
        await sportsCore
            .DidNotReceiveWithAnyArgs()
            .GetOrCreateAthleteProfileAsync(default, default, default);
        await sportsCore
            .DidNotReceiveWithAnyArgs()
            .GetAthleteParticipationsAsync(default, default, default);
    }

    [Fact]
    public async Task SportsOperations_WhenCallerTenantDisabledAndTargetTenantEnabled_ShouldFailClosed()
    {
        var sportsCore = Substitute.For<ISportsCoreContract>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TenantId);

        var capabilities = Substitute.For<ICommercialCapabilityResolver>();
        capabilities
            .ResolveAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(CreateCapabilities(TenantId, deployed: true, enabled: false));
        capabilities
            .ResolveAsync(OtherTenantId, Arg.Any<CancellationToken>())
            .Returns(CreateCapabilities(OtherTenantId, deployed: true, enabled: true));

        var sut = new CrmSportsContract(sportsCore, capabilities, currentUser, localizer: null);

        var profileRes = await sut.GetOrCreateAthleteProfileAsync(OtherTenantId, Guid.NewGuid());

        AssertDisabledForbidden(profileRes);
        await sportsCore
            .DidNotReceiveWithAnyArgs()
            .GetOrCreateAthleteProfileAsync(default, default, default);
    }

    [Fact]
    public async Task SportsOperations_WhenSportsCoreDeployedAndEnabled_ShouldDelegate()
    {
        var sportsCore = Substitute.For<ISportsCoreContract>();
        sportsCore
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<SportDto>>([]));

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(TenantId);

        var capabilities = Substitute.For<ICommercialCapabilityResolver>();
        capabilities
            .ResolveAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(CreateCapabilities(TenantId, deployed: true, enabled: true));

        var sut = new CrmSportsContract(sportsCore, capabilities, currentUser, localizer: null);
        var result = await sut.GetActiveSportsAsync();

        result.IsSuccess.Should().BeTrue();
        await sportsCore.Received(1).GetActiveSportsAsync(Arg.Any<CancellationToken>());
    }

    private static CommercialCapabilities CreateCapabilities(
        Guid tenantId,
        bool deployed,
        bool enabled
    ) =>
        new(
            TenantId: tenantId,
            CatalogPricingDeployed: false,
            CatalogPricingEnabled: false,
            FinanceDeployed: false,
            FinanceEnabled: false,
            VenueDeployed: false,
            VenueEnabled: false,
            SportsCoreDeployed: deployed,
            SportsCoreEnabled: enabled
        );

    private static void AssertDisabledForbidden<T>(Result<T> result, string? expectedMessage = null)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("crm.sportsCapabilityDisabled");
        result.Error.Message.Should().NotBeNullOrWhiteSpace();
        if (expectedMessage is not null)
        {
            result.Error.Message.Should().Be(expectedMessage);
        }
    }
}
