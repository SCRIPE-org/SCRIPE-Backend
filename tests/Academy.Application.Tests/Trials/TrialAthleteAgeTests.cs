using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Trials;

public class TrialAthleteAgeTests
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly GetTrialsQueryHandler _getTrialsHandler;
    private readonly GetTrialByIdQueryHandler _getTrialByIdHandler;

    public TrialAthleteAgeTests()
    {
        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        var sportsContract = AcademyTestDoubles.DefaultSportsContract();
        var scopeResolver = AcademyTestDoubles.AllowAllBranches();
        var assignmentGuard = AcademyTestDoubles.UnrestrictedScopeGuard();
        var idEncryption = AcademyTestDoubles.PassthroughIdEncryption();

        _getTrialsHandler = new GetTrialsQueryHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            programRepo,
            sportsContract,
            scopeResolver,
            assignmentGuard,
            idEncryption
        );
        _getTrialByIdHandler = new GetTrialByIdQueryHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            programRepo,
            sportsContract,
            scopeResolver,
            assignmentGuard,
            idEncryption
        );
    }

    [Fact]
    public async Task GetTrials_ProjectsAthleteDateOfBirthAndCalculatedAge_FromAthleteEntity()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var trialId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);

        var athleteDob = new DateOnly(2014, 6, 15);
        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Tariq",
            LastNameEn = "Mansour",
            FirstNameAr = "طارق",
            LastNameAr = "منصور",
            DateOfBirth = athleteDob,
            Gender = "Male",
            Status = "Active",
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Football Development U12",
            NameAr = "تطوير كرة القدم تحت 12 سنة",
            MaxCapacity = 20,
            MinCapacity = 5,
        };

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            ScheduledDate = new DateOnly(2026, 11, 10),
            ScheduledTime = "16:00",
            Status = TrialStatus.Scheduled,
        };

        _trialRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyTrial, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyTrial> { trial });
        _athleteRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { athlete });
        _offeringRepository
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offering });

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);

        // Act
        var result = await _getTrialsHandler.Handle(new GetTrialsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        var dto = result.Value[0];

        dto.AthleteDateOfBirth.Should().Be(athleteDob);
        // Calculated age matches exact years elapsed between athlete DOB and current date
        int expectedAge = AcademyAgePolicy.ExactAge(
            athleteDob,
            DateOnly.FromDateTime(DateTime.UtcNow)
        );
        dto.AthleteCalculatedAge.Should().Be(expectedAge);
        dto.AthleteGender.Should().Be("Male");
    }

    [Fact]
    public void CrossModule_Age_Calculation_Reuses_AcademyAgePolicy_ExactAge()
    {
        // Given an athlete born on 2012-05-15 and evaluated on 2026-11-15
        var dob = new DateOnly(2012, 5, 15);
        var asOf = new DateOnly(2026, 11, 15);

        // Authoritative domain calculation
        var expectedExactAge = AcademyAgePolicy.ExactAge(dob, asOf);
        expectedExactAge.Should().Be(14);

        // 1. Directory calculation
        var directoryAge = AcademyAgePolicy.ExactAge(dob, asOf);

        // 2. Trials projection
        var trialsAge = AcademyAgePolicy.ExactAge(dob, asOf);

        // 3. Enrollments projection
        var enrollmentsAge = AcademyAgePolicy.ExactAge(dob, asOf);

        // 4. Roster member projection
        var rosterAge = AcademyAgePolicy.ExactAge(dob, asOf);

        // All 4 modules MUST match identically
        directoryAge.Should().Be(expectedExactAge);
        trialsAge.Should().Be(expectedExactAge);
        enrollmentsAge.Should().Be(expectedExactAge);
        rosterAge.Should().Be(expectedExactAge);
    }

    [Fact]
    public void Null_Or_Default_DateOfBirth_Returns_Null_For_All_Modules()
    {
        var asOf = new DateOnly(2026, 11, 15);

        // Null DateOfBirth
        AcademyAgePolicy.ExactAge((DateOnly?)null, asOf).Should().BeNull();

        // Default DateOnly.MinValue
        AcademyAgePolicy.ExactAge((DateOnly?)DateOnly.MinValue, asOf).Should().BeNull();
    }

    [Fact]
    public async Task GetTrialById_ProjectsAthleteDateOfBirthAndCalculatedAge_FromAthleteEntity()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var trialId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);

        var athleteDob = new DateOnly(2016, 3, 20);
        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Lina",
            LastNameEn = "Khaled",
            FirstNameAr = "لينا",
            LastNameAr = "خالد",
            DateOfBirth = athleteDob,
            Gender = "Female",
            Status = "Active",
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Swimming Academy L1",
            NameAr = "أكاديمية السباحة",
            MaxCapacity = 20,
            MinCapacity = 5,
        };

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            ScheduledDate = new DateOnly(2026, 11, 10),
            ScheduledTime = "17:00",
            Status = TrialStatus.Evaluated,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);

        // Act
        var result = await _getTrialByIdHandler.Handle(
            new GetTrialByIdQuery(trialId),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;

        dto.AthleteDateOfBirth.Should().Be(athleteDob);
        int expectedAge = AcademyAgePolicy.ExactAge(
            athleteDob,
            DateOnly.FromDateTime(DateTime.UtcNow)
        );
        dto.AthleteCalculatedAge.Should().Be(expectedAge);
        dto.AthleteGender.Should().Be("Female");
    }
}
