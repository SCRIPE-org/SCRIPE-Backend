using Core.Application.Abstractions;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using NSubstitute;
using AwesomeAssertions;
using System.Linq.Expressions;

namespace Academy.Application.Tests.Queries;

public class AcademyOverviewTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<IAcademyRepository<AcademyProgram>>();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<IAcademyRepository<ProgramOffering>>();
    private readonly GetAcademyOverviewQueryHandler _handler;

    public AcademyOverviewTests()
    {
        _handler = new GetAcademyOverviewQueryHandler(_programRepository, _offeringRepository, _currentUser, _localizer);
    }

    [Fact]
    public async Task Handle_WithValidTenant_ReturnsTruthfulSetupOverview()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _programRepository.CountAsync(Arg.Any<Expression<Func<AcademyProgram, bool>>>(), Arg.Any<CancellationToken>()).Returns(0);
        _programRepository.CountAsync((Expression<Func<AcademyProgram, bool>>?)null, Arg.Any<CancellationToken>()).Returns(0);
        _offeringRepository.CountAsync(Arg.Any<Expression<Func<ProgramOffering, bool>>>(), Arg.Any<CancellationToken>()).Returns(0);

        var query = new GetAcademyOverviewQuery();

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.IsEnabled.Should().BeTrue();
        result.Value.TenantId.Should().Be(tenantId.ToString());
        result.Value.MaxAthletes.Should().BeNull("Quotas must not be faked with -1 prior to configuration");
        result.Value.MaxPrograms.Should().BeNull();
        result.Value.MaxTrainingGroups.Should().BeNull();
        result.Value.ActiveProgramsCount.Should().Be(0);
        result.Value.ActiveOfferingsCount.Should().Be(0);
        result.Value.ActiveEnrollmentsCount.Should().Be(0);
        result.Value.PendingTrialsCount.Should().Be(0);
        result.Value.SetupStatus.Should().Be("NotConfigured");
        result.Value.IsConfigured.Should().BeFalse();
        result.Value.ConfiguredFeatures.Should().Contain("Programs");
        result.Value.ConfiguredFeatures.Should().Contain("Attendance");
    }

    [Fact]
    public async Task Handle_WithActiveOfferings_ReturnsConfiguredStatus()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _programRepository.CountAsync(Arg.Any<Expression<Func<AcademyProgram, bool>>>(), Arg.Any<CancellationToken>()).Returns(3);
        _programRepository.CountAsync((Expression<Func<AcademyProgram, bool>>?)null, Arg.Any<CancellationToken>()).Returns(3);
        _offeringRepository.CountAsync(Arg.Any<Expression<Func<ProgramOffering, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);

        var query = new GetAcademyOverviewQuery();

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SetupStatus.Should().Be("Configured");
        result.Value.IsConfigured.Should().BeTrue();
        result.Value.ActiveProgramsCount.Should().Be(3);
        result.Value.ActiveOfferingsCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_WithoutTenant_ReturnsUnauthorizedFailure()
    {
        // Arrange
        _currentUser.TenantId.Returns((Guid?)null);
        var query = new GetAcademyOverviewQuery();

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Unauthorized);
    }
}
