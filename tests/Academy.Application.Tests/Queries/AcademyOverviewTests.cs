using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Queries;

public class AcademyOverviewTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IFeatureChecker _featureChecker = AcademyTestDoubles.EnabledFeatures();
    private readonly GetAcademyOverviewQueryHandler _handler;

    public AcademyOverviewTests()
    {
        _handler = new GetAcademyOverviewQueryHandler(
            _programRepository,
            _offeringRepository,
            _currentUser,
            _localizer,
            _enrollmentRepository,
            _trialRepository,
            _featureChecker,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.PassthroughIdEncryption(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );
    }

    [Fact]
    public async Task Handle_WithValidTenant_ReturnsTruthfulSetupOverview()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _programRepository
            .CountAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _programRepository
            .CountAsync((Expression<Func<AcademyProgram, bool>>?)null, Arg.Any<CancellationToken>())
            .Returns(0);
        _offeringRepository
            .CountAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var query = new GetAcademyOverviewQuery();

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.IsEnabled.Should().BeTrue();
        result.Value.TenantId.Should().Be($"enc-{tenantId:N}");
        result.Value.MaxAthletes.Should().Be(-1);
        result.Value.MaxPrograms.Should().Be(-1);
        result.Value.MaxTrainingGroups.Should().Be(-1);
        result.Value.ActiveProgramsCount.Should().Be(0);
        result.Value.ActiveOfferingsCount.Should().Be(0);
        result.Value.ActiveEnrollmentsCount.Should().Be(0);
        result.Value.PendingTrialsCount.Should().Be(0);
        result.Value.SetupStatus.Should().Be("NotConfigured");
        result.Value.IsConfigured.Should().BeFalse();
        result.Value.ConfiguredFeatures.Should().Contain("Programs");
        result.Value.ConfiguredFeatures.Should().Contain("Groups");
    }

    [Fact]
    public async Task Handle_WithActiveOfferings_ReturnsConfiguredStatus()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var branchId = Guid.NewGuid();
        _programRepository
            .CountAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(3);
        _programRepository
            .CountAsync((Expression<Func<AcademyProgram, bool>>?)null, Arg.Any<CancellationToken>())
            .Returns(3);
        _offeringRepository
            .CountAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(2);
        _offeringRepository
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ProgramOffering>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        BranchId = branchId,
                        Status = OfferingStatus.OpenForEnrollment,
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        BranchId = branchId,
                        Status = OfferingStatus.OpenForEnrollment,
                    },
                }
            );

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
    public async Task Handle_WithMultipleActiveEnrollmentsForSameAthlete_CountsDistinctActiveEnrolledAthletes()
    {
        // Arrange (DEF-008: 1 athlete with 2 active enrollments must count as 1 distinct athlete)
        var tenantId = Guid.NewGuid();
        var athlete1Id = Guid.NewGuid();
        var athlete2Id = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _offeringRepository
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ProgramOffering>
                {
                    new()
                    {
                        Id = offeringId,
                        TenantId = tenantId,
                        BranchId = branchId,
                        Status = OfferingStatus.OpenForEnrollment,
                    },
                }
            );

        var enrollments = new List<AcademyEnrollment>
        {
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = offeringId,
                AthleteId = athlete1Id,
                EnrollmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Status = EnrollmentStatus.Active,
            },
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = offeringId,
                AthleteId = athlete1Id,
                EnrollmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Status = EnrollmentStatus.Active,
            },
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = offeringId,
                AthleteId = athlete2Id,
                EnrollmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Status = EnrollmentStatus.Active,
            },
        };

        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(enrollments);

        var query = new GetAcademyOverviewQuery();

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result
            .Value.ActiveEnrollmentsCount.Should()
            .Be(
                2,
                "Athlete 1 has 2 enrollments and Athlete 2 has 1, yielding 2 distinct active enrolled athletes."
            );
        result.Value.ActiveEnrolledAthletesCount.Should().Be(2);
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
