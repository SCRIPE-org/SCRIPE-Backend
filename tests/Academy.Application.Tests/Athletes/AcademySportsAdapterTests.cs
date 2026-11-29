using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Infrastructure.Adapters;
using NSubstitute;
using Xunit;
using SportsCoreContract = SportsCore.Application.Contracts.ISportsCoreContract;
using SportsCoreDtos = SportsCore.Application.DTOs;

namespace Academy.Application.Tests.Athletes;

public sealed class AcademySportsAdapterTests
{
    private readonly SportsCoreContract _sportsCoreContract = Substitute.For<SportsCoreContract>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly AcademySportsAdapter _sut;

    private readonly Guid _tenantId = Guid.Parse("20f9b1d7-8b80-45dd-af04-1a367a4a2813");
    private readonly Guid _sportId = Guid.NewGuid();
    private readonly Guid _disciplineId = Guid.NewGuid();
    private readonly Guid _athleteProfileId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();

    public AcademySportsAdapterTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _sut = new AcademySportsAdapter(_sportsCoreContract, _currentUser);
    }

    [Fact]
    public async Task GetActiveSportsAsync_MapsAllFieldsCorrectly()
    {
        var sportsCoreList = new List<SportsCoreDtos.SportDto>
        {
            new(_sportId, "FOOTBALL", "Football", "كرة القدم", "Football desc", "وصف كرة القدم", true)
        };
        _sportsCoreContract.GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(sportsCoreList);

        var result = await _sut.GetActiveSportsAsync();

        result.Should().HaveCount(1);
        var mapped = result[0];
        mapped.Id.Should().Be(_sportId);
        mapped.Code.Should().Be("FOOTBALL");
        mapped.NameEn.Should().Be("Football");
        mapped.NameAr.Should().Be("كرة القدم");
        mapped.DescriptionEn.Should().Be("Football desc");
        mapped.DescriptionAr.Should().Be("وصف كرة القدم");
        mapped.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetDisciplinesBySportAsync_MapsAllFieldsCorrectly()
    {
        var disciplinesList = new List<SportsCoreDtos.DisciplineDto>
        {
            new(_disciplineId, _sportId, "11-A-SIDE", "11-a-side", "11 ضد 11", null, null, true)
        };
        _sportsCoreContract.GetDisciplinesBySportAsync(_sportId, Arg.Any<CancellationToken>())
            .Returns(disciplinesList);

        var result = await _sut.GetDisciplinesBySportAsync(_sportId);

        result.Should().HaveCount(1);
        var mapped = result[0];
        mapped.Id.Should().Be(_disciplineId);
        mapped.SportId.Should().Be(_sportId);
        mapped.Code.Should().Be("11-A-SIDE");
        mapped.NameEn.Should().Be("11-a-side");
        mapped.NameAr.Should().Be("11 ضد 11");
        mapped.DescriptionEn.Should().BeNull();
        mapped.DescriptionAr.Should().BeNull();
        mapped.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetOrCreateAthleteProfileAsync_MapsProfileAndParticipations()
    {
        var partyId = Guid.NewGuid();
        var partId = Guid.NewGuid();
        var sportsCoreProfile = new SportsCoreDtos.AthleteProfileDto(
            _athleteProfileId,
            partyId,
            _tenantId,
            true,
            new List<SportsCoreDtos.AthleteSportParticipationDto>
            {
                new(partId, _athleteProfileId, _sportId, "Football", "كرة القدم", _disciplineId, "11-a-side", "11 ضد 11", "Intermediate", new DateOnly(2026, 1, 1), true)
            }
        );

        _sportsCoreContract.GetOrCreateAthleteProfileAsync(_tenantId, partyId, Arg.Any<CancellationToken>())
            .Returns(sportsCoreProfile);

        var result = await _sut.GetOrCreateAthleteProfileAsync(_tenantId, partyId);

        result.Id.Should().Be(_athleteProfileId);
        result.PartyId.Should().Be(partyId);
        result.TenantId.Should().Be(_tenantId);
        result.IsActive.Should().BeTrue();
        result.Participations.Should().HaveCount(1);
        var part = result.Participations[0];
        part.Id.Should().Be(partId);
        part.AthleteProfileId.Should().Be(_athleteProfileId);
        part.SportId.Should().Be(_sportId);
        part.SportNameEn.Should().Be("Football");
        part.DisciplineId.Should().Be(_disciplineId);
        part.SkillLevel.Should().Be("Intermediate");
    }

    [Fact]
    public async Task GetAthleteParticipationsAsync_WithoutExplicitTenant_PassesAmbientTenant()
    {
        var parts = new List<SportsCoreDtos.AthleteSportParticipationDto>
        {
            new(Guid.NewGuid(), _athleteProfileId, _sportId, "Football", "كرة القدم", null, null, null, "Advanced", new DateOnly(2026, 2, 1), true)
        };

        _sportsCoreContract.GetAthleteParticipationsAsync(_athleteProfileId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(parts);

        var result = await _sut.GetAthleteParticipationsAsync(_athleteProfileId);

        result.Should().HaveCount(1);
        await _sportsCoreContract.Received(1).GetAthleteParticipationsAsync(_athleteProfileId, _tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCoachProfilesAsync_WithoutExplicitTenant_PassesAmbientTenant()
    {
        var coachProfiles = new List<SportsCoreDtos.CoachSportProfileDto>
        {
            new(Guid.NewGuid(), _staffMemberId, _tenantId, _sportId, "Football", "كرة القدم", null, null, null, "UEFA-A", "LIC-12345", new DateOnly(2028, 1, 1), true)
        };

        _sportsCoreContract.GetCoachProfilesAsync(_staffMemberId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(coachProfiles);

        var result = await _sut.GetCoachProfilesAsync(_staffMemberId);

        result.Should().HaveCount(1);
        var coach = result[0];
        coach.StaffMemberId.Should().Be(_staffMemberId);
        coach.QualificationLevel.Should().Be("UEFA-A");
        coach.LicenseNumber.Should().Be("LIC-12345");
        await _sportsCoreContract.Received(1).GetCoachProfilesAsync(_staffMemberId, _tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IsCoachQualifiedForSportAsync_DelegatesDirectly()
    {
        _sportsCoreContract.IsCoachQualifiedForSportAsync(_tenantId, _staffMemberId, _sportId, _disciplineId, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _sut.IsCoachQualifiedForSportAsync(_tenantId, _staffMemberId, _sportId, _disciplineId);

        result.Should().BeTrue();
        await _sportsCoreContract.Received(1).IsCoachQualifiedForSportAsync(_tenantId, _staffMemberId, _sportId, _disciplineId, Arg.Any<CancellationToken>());
    }
}
