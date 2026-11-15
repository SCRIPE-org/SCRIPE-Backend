using System;
using System.Threading;
using System.Threading.Tasks;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Enrollments;

public class AgeEligibilityTests
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<IAcademyRepository<AcademyAthlete>>();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<IAcademyRepository<ProgramOffering>>();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<IAcademyRepository<AcademyProgram>>();
    private readonly IAcademyRepository<AcademySeason> _seasonRepository = Substitute.For<IAcademyRepository<AcademySeason>>();
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<IAcademyRepository<AcademyTrial>>();
    private readonly IAcademyRepository<TrainingGroup> _groupRepository = Substitute.For<IAcademyRepository<TrainingGroup>>();
    private readonly IAcademyRepository<GroupMembership> _membershipRepository = Substitute.For<IAcademyRepository<GroupMembership>>();
    private readonly ICatalogPricingContract _pricingContract = Substitute.For<ICatalogPricingContract>();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Guid _seasonId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _groupId = Guid.NewGuid();

    public AgeEligibilityTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);

        _pricingContract.ValidateOrResolveQuoteAsync(
            Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(Result.Success(new CatalogQuoteValidationDto(
                Guid.NewGuid(), ci.ArgAt<Guid>(2), ci.ArgAt<Guid>(3), 1000m, "SAR", DateTime.UtcNow.AddDays(7), true))));
    }

    [Fact]
    public void ExactAge_Calculates_Exact_Years_Elapsed_For_Safeguarding()
    {
        // Athlete born on Nov 15, 2008 evaluated on Nov 15, 2026 -> Exactly 18
        var dob1 = new DateOnly(2008, 11, 15);
        var asOf = new DateOnly(2026, 11, 15);
        AcademyAgePolicy.ExactAge(dob1, asOf).Should().Be(18);

        // Athlete born on Nov 16, 2008 evaluated on Nov 15, 2026 -> 17 (minor safeguarding applies)
        var dob2 = new DateOnly(2008, 11, 16);
        AcademyAgePolicy.ExactAge(dob2, asOf).Should().Be(17);
    }

    [Fact]
    public void CompetitionAge_Calculates_Birth_Year_Difference_Anchored_To_Season_Reference_Year()
    {
        // Season reference year 2026, born anywhere in 2012 -> CompetitionAge = 14
        var dobMay = new DateOnly(2012, 5, 20);
        var dobDec = new DateOnly(2012, 12, 31);
        AcademyAgePolicy.CompetitionAge(dobMay, 2026).Should().Be(14);
        AcademyAgePolicy.CompetitionAge(dobDec, 2026).Should().Be(14);
    }

    [Fact]
    public async Task OverAge_Athlete_Is_Hard_Blocked_On_Enrollment_Even_With_Override_Permission()
    {
        // Arrange: Program MinAge 8, MaxAge 10. Season reference year 2026.
        // Athlete born in 2012 -> CompetitionAge = 14 (Over-age)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Tariq",
            LastNameEn = "OverAge",
            DateOfBirth = new DateOnly(2012, 5, 10),
            Status = "Active"
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Falcons U10",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };
        _offeringRepository.GetByIdAsync(_offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30)
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _trialRepository, _pricingContract, _unitOfWork, _currentUser,
            _programRepository, _seasonRepository, _auditService);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: "Coach override requested"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: Over-age is ALWAYS hard-blocked!
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleOverAge");
    }

    [Fact]
    public async Task UnderAge_Athlete_Without_Override_Permission_Is_Blocked()
    {
        // Arrange: Program MinAge 8, MaxAge 10. Born in 2019 -> CompAge 7.
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Sami",
            LastNameEn = "UnderAge",
            DateOfBirth = new DateOnly(2019, 3, 1),
            Status = "Active"
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Falcons U10",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };
        _offeringRepository.GetByIdAsync(_offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30)
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(false);
        _currentUser.HasPermission("academy-enrollments.override").Returns(false);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _trialRepository, _pricingContract, _unitOfWork, _currentUser,
            _programRepository, _seasonRepository, _auditService);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: "Exceptional player"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: Blocked due to missing permission
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleUnderAge");
    }

    [Fact]
    public async Task UnderAge_Athlete_Without_Justification_Is_Blocked_Even_With_Permission()
    {
        // Arrange
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Sami",
            LastNameEn = "UnderAge",
            DateOfBirth = new DateOnly(2019, 3, 1),
            Status = "Active"
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Falcons U10",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };
        _offeringRepository.GetByIdAsync(_offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30)
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _trialRepository, _pricingContract, _unitOfWork, _currentUser,
            _programRepository, _seasonRepository, _auditService);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: "" // Empty justification
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: Blocked due to missing mandatory justification
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleUnderAge");
    }

    [Fact]
    public async Task UnderAge_Athlete_With_Permission_And_Justification_Succeeds_And_Logs_Structured_Audit()
    {
        // Arrange
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Sami",
            LastNameEn = "UnderAge",
            DateOfBirth = new DateOnly(2019, 3, 1),
            Status = "Active"
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Falcons U10",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };
        _offeringRepository.GetByIdAsync(_offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30)
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _trialRepository, _pricingContract, _unitOfWork, _currentUser,
            _programRepository, _seasonRepository, _auditService);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: "Exceptional technical proficiency confirmed by Head Coach"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: Succeeds
        result.IsSuccess.Should().BeTrue();

        // Structured Audit must be recorded
        await _auditService.Received(1).LogEntityChangeAsync(
            "AgeOverride",
            "AcademyEnrollment",
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Is<string?>(s => s != null && s.Contains("Exceptional technical proficiency") && s.Contains("UnderAgeEnrollmentOverride")),
            "AgeEligibilityOverride",
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task AssignAthleteToGroup_OverAge_Is_Hard_Blocked()
    {
        // Arrange
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "OverAge",
            DateOfBirth = new DateOnly(2011, 2, 10), // CompAge 15 vs MaxAge 10
            Status = "Active"
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Falcons U10",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };
        _offeringRepository.GetByIdAsync(_offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var group = new TrainingGroup
        {
            Id = _groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Falcons U10 Squad A",
            MaxCapacity = 15,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active
        };
        _groupRepository.GetByIdAsync(_groupId, Arg.Any<CancellationToken>()).Returns(group);

        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athlete.Id,
            OfferingId = offering.Id,
            Status = EnrollmentStatus.Active
        };
        _enrollmentRepository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30)
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);

        var handler = new AssignAthleteToGroupCommandHandler(
            _groupRepository, _enrollmentRepository, _athleteRepository, _membershipRepository, _offeringRepository, _unitOfWork, _currentUser,
            _programRepository, _seasonRepository, _auditService);

        var command = new AssignAthleteToGroupCommand(
            GroupId: group.Id,
            EnrollmentId: enrollment.Id,
            AgeOverrideJustification: "Attempting to assign over-age player"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: Hard blocked!
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleOverAge");
    }
}
