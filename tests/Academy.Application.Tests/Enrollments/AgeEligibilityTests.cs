using System;
using System.Threading;
using System.Threading.Tasks;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Enrollments;

public class AgeEligibilityTests
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyRepository<AcademySeason> _seasonRepository = Substitute.For<
        IAcademyRepository<AcademySeason>
    >();
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IAcademyRepository<TrainingGroup> _groupRepository = Substitute.For<
        IAcademyRepository<TrainingGroup>
    >();
    private readonly IAcademyRepository<GroupMembership> _membershipRepository = Substitute.For<
        IAcademyRepository<GroupMembership>
    >();
    private readonly ICatalogPricingContract _pricingContract =
        Substitute.For<ICatalogPricingContract>();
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

        _pricingContract
            .ValidateOrResolveQuoteAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<decimal?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new CatalogQuoteValidationDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(2),
                            ci.ArgAt<Guid>(3),
                            1000m,
                            "SAR",
                            DateTime.UtcNow.AddDays(7),
                            true
                        )
                    )
                )
            );
    }

    // =========================================================================
    // 1. Policy Unit Tests: ExactAge & CompetitionAge & SeasonReferenceYear
    // =========================================================================

    [Fact]
    public void ExactAge_Calculates_Exact_Years_Elapsed_For_Safeguarding()
    {
        var dob1 = new DateOnly(2008, 11, 15);
        var asOf = new DateOnly(2026, 11, 15);
        AcademyAgePolicy.ExactAge(dob1, asOf).Should().Be(18);

        var dob2 = new DateOnly(2008, 11, 16);
        AcademyAgePolicy.ExactAge(dob2, asOf).Should().Be(17);

        // Null / MinValue handling
        AcademyAgePolicy.ExactAge(null, asOf).Should().BeNull();
        AcademyAgePolicy.ExactAge(DateOnly.MinValue, asOf).Should().Be(0);
    }

    [Fact]
    public void CompetitionAge_Calculates_Birth_Year_Difference_Anchored_To_Season_Reference_Year()
    {
        var dobMay = new DateOnly(2012, 5, 20);
        var dobDec = new DateOnly(2012, 12, 31);
        AcademyAgePolicy.CompetitionAge(dobMay, 2026).Should().Be(14);
        AcademyAgePolicy.CompetitionAge(dobDec, 2026).Should().Be(14);

        // Null handling
        AcademyAgePolicy.CompetitionAge(null, 2026).Should().BeNull();
    }

    [Fact]
    public void SeasonReferenceYear_Spanning_YearEnd_Anchors_To_Ending_Year()
    {
        // Multi-year season: Sept 1, 2026 to June 30, 2027 -> 2027
        var startMulti = new DateOnly(2026, 9, 1);
        var endMulti = new DateOnly(2027, 6, 30);
        AcademyAgePolicy.SeasonReferenceYear(startMulti, endMulti).Should().Be(2027);

        // Single-year season: Jan 1, 2026 to Dec 31, 2026 -> 2026
        var startSingle = new DateOnly(2026, 1, 1);
        var endSingle = new DateOnly(2026, 12, 31);
        AcademyAgePolicy.SeasonReferenceYear(startSingle, endSingle).Should().Be(2026);
    }

    // =========================================================================
    // 2. Server-Side Override Matrix Tests (Permission Yes/No x Justification Yes/No)
    // =========================================================================

    [Theory]
    [InlineData(true, true, true)] // Under-age + Permitted + Justified -> SUCCEEDS (IsAgeOverride = true)
    [InlineData(true, false, false)] // Under-age + Permitted + Unjustified -> BLOCKED
    [InlineData(false, true, false)] // Under-age + No Perm + Justified -> BLOCKED
    [InlineData(false, false, false)] // Under-age + No Perm + Unjustified -> BLOCKED
    public async Task UnderAge_Override_Matrix_Tests(
        bool hasPermission,
        bool hasJustification,
        bool expectedSuccess
    )
    {
        // Program: MinAge 8, MaxAge 10. Season: 2026 (RefYear 2026).
        // Athlete born in 2019 -> CompAge = 2026 - 2019 = 7 (Under-age, min-1)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Matrix",
            LastNameEn = "Athlete",
            DateOfBirth = new DateOnly(2019, 5, 10),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Matrix Offering",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Matrix Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(hasPermission);
        _currentUser.HasPermission("academy-enrollments.override").Returns(hasPermission);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: hasJustification
                ? "Coaching staff verified technical readiness"
                : ""
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().Be(expectedSuccess);
        if (expectedSuccess)
        {
            result.Value.IsAgeOverride.Should().BeTrue();
        }
        else
        {
            result.Error.Code.Should().Be("AgeIneligibleUnderAge");
        }
    }

    [Theory]
    [InlineData(true, true)] // Over-age + Permitted + Justified -> ALWAYS BLOCKED
    [InlineData(true, false)] // Over-age + Permitted + Unjustified -> ALWAYS BLOCKED
    [InlineData(false, true)] // Over-age + No Perm + Justified -> ALWAYS BLOCKED
    [InlineData(false, false)] // Over-age + No Perm + Unjustified -> ALWAYS BLOCKED
    public async Task OverAge_Always_Hard_Blocked_Regardless_Of_Override_Matrix(
        bool hasPermission,
        bool hasJustification
    )
    {
        // Program: MinAge 8, MaxAge 10. Season: 2026.
        // Athlete born in 2012 -> CompAge = 2026 - 2012 = 14 (Over-age)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "OverAge",
            LastNameEn = "Athlete",
            DateOfBirth = new DateOnly(2012, 5, 10),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "OverAge Offering",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "U10 Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(hasPermission);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            AgeOverrideJustification: hasJustification ? "Attempting over-age override" : ""
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleOverAge");
    }

    // =========================================================================
    // 3. Boundary Tests (min-1, min, max, max+1, no DOB, no bounds)
    // =========================================================================

    [Theory]
    [InlineData(2019, "MinMinus1_UnderAge")] // CompAge 7 -> Under-age (blocked without override)
    [InlineData(2018, "Min_Eligible")] // CompAge 8 -> Exactly MinAge (Eligible)
    [InlineData(2016, "Max_Eligible")] // CompAge 10 -> Exactly MaxAge (Eligible)
    [InlineData(2015, "MaxPlus1_OverAge")] // CompAge 11 -> Over-age (Hard blocked)
    public async Task Boundary_Age_Tests(int birthYear, string scenario)
    {
        // Program: MinAge 8, MaxAge 10. Season: RefYear 2026.
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = scenario,
            LastNameEn = "Test",
            DateOfBirth = new DateOnly(birthYear, 6, 1),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Boundary Offering",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Boundary Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(false);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id
        );

        var result = await handler.Handle(command, CancellationToken.None);

        if (scenario == "Min_Eligible" || scenario == "Max_Eligible")
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.IsAgeOverride.Should().BeFalse();
        }
        else if (scenario == "MinMinus1_UnderAge")
        {
            result.IsSuccess.Should().BeFalse();
            result.Error.Code.Should().Be("AgeIneligibleUnderAge");
        }
        else if (scenario == "MaxPlus1_OverAge")
        {
            result.IsSuccess.Should().BeFalse();
            result.Error.Code.Should().Be("AgeIneligibleOverAge");
        }
    }

    [Fact]
    public async Task No_DOB_Athlete_Fails_Validation_When_Program_Has_Bounds()
    {
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "NoDOB",
            LastNameEn = "Athlete",
            DateOfBirth = default, // No DOB recorded
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Bounded Offering",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Bounded Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("MissingDateOfBirth");
    }

    [Fact]
    public async Task No_Bounds_Program_Allows_Any_Athlete_Even_Without_DOB()
    {
        // Program MinAge 0, MaxAge 0 (unbounded)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "AnyAge",
            LastNameEn = "Athlete",
            DateOfBirth = default,
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Open Offering",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Open Program",
            MinAge = 0,
            MaxAge = 0,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsAgeOverride.Should().BeFalse();
    }

    // =========================================================================
    // 4. Path Tests: TransferAthleteGroup & AssignAthleteToGroup & Trial->Enroll
    // =========================================================================

    [Fact]
    public async Task TransferAthleteGroup_OverAge_Is_Hard_Blocked()
    {
        // Source group -> Target group with MinAge 8, MaxAge 10.
        // Athlete born in 2011 -> CompAge = 15 (Over-age)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Transfer",
            DateOfBirth = new DateOnly(2011, 2, 10),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var sourceGroup = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Source Group",
            MaxCapacity = 15,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(sourceGroup.Id, Arg.Any<CancellationToken>())
            .Returns(sourceGroup);

        var targetGroup = new TrainingGroup
        {
            Id = _groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Target Group U10",
            MaxCapacity = 15,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(targetGroup.Id, Arg.Any<CancellationToken>())
            .Returns(targetGroup);

        var membership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = sourceGroup.Id,
            AthleteId = athlete.Id,
            EnrollmentId = Guid.NewGuid(),
            Status = GroupMembershipStatus.Active,
        };
        _membershipRepository
            .GetByIdAsync(membership.Id, Arg.Any<CancellationToken>())
            .Returns(membership);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Target Offering",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Target Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30), // Spans year-end -> RefYear 2027
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);
        _currentUser.HasPermission("academy-enrollments.override").Returns(true);

        var handler = new TransferAthleteGroupCommandHandler(
            _groupRepository,
            _membershipRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new TransferAthleteGroupCommand(
            CurrentMembershipId: membership.Id,
            TargetGroupId: targetGroup.Id,
            Reason: "Age transfer test",
            AgeOverrideJustification: "Attempting to transfer over-age athlete"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleOverAge");
    }

    [Fact]
    public async Task TransferAthleteGroup_UnderAge_With_Permission_And_Justification_Succeeds()
    {
        // Athlete born in 2020 -> CompAge in 2027 = 7 (Under-age vs MinAge 8)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Karim",
            LastNameEn = "UnderAgeTransfer",
            DateOfBirth = new DateOnly(2020, 3, 1),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var sourceGroup = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Source Group",
            MaxCapacity = 15,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(sourceGroup.Id, Arg.Any<CancellationToken>())
            .Returns(sourceGroup);

        var targetGroup = new TrainingGroup
        {
            Id = _groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Target Group U10",
            MaxCapacity = 15,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(targetGroup.Id, Arg.Any<CancellationToken>())
            .Returns(targetGroup);

        var membership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = sourceGroup.Id,
            AthleteId = athlete.Id,
            EnrollmentId = Guid.NewGuid(),
            Status = GroupMembershipStatus.Active,
        };
        _membershipRepository
            .GetByIdAsync(membership.Id, Arg.Any<CancellationToken>())
            .Returns(membership);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            SeasonId = _seasonId,
            NameEn = "Target Offering",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Target Program",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2027, 6, 30), // RefYear 2027
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);
        _currentUser.HasPermission("academy-enrollments.override").Returns(true);

        var handler = new TransferAthleteGroupCommandHandler(
            _groupRepository,
            _membershipRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new TransferAthleteGroupCommand(
            CurrentMembershipId: membership.Id,
            TargetGroupId: targetGroup.Id,
            Reason: "Age transfer test",
            AgeOverrideJustification: "Exceptional player advancement authorized by Academy Director"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _auditService
            .Received(1)
            .LogEntityChangeAsync(
                "AgeOverride",
                "GroupMembership",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Is<string?>(s => s != null && s.Contains("UnderAgeGroupTransferOverride")),
                "AgeEligibilityOverride",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Trial_To_Enrollment_Path_Enforces_Age_Eligibility()
    {
        // Athlete qualified from Trial TRI-001 born in 2011 (CompAge 15 vs MaxAge 10)
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "TrialGraduate",
            LastNameEn = "OverAge",
            DateOfBirth = new DateOnly(2011, 4, 1),
            Status = "Active",
        };
        _athleteRepository.GetByIdAsync(athlete.Id, Arg.Any<CancellationToken>()).Returns(athlete);

        var trial = new AcademyTrial
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athlete.Id,
            OfferingId = _offeringId,
            Status = TrialStatus.Accepted,
        };
        _trialRepository.GetByIdAsync(trial.Id, Arg.Any<CancellationToken>()).Returns(trial);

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
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Football U10",
            MinAge = 8,
            MaxAge = 10,
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);

        var season = new AcademySeason
        {
            Id = _seasonId,
            TenantId = _tenantId,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
        };
        _seasonRepository.GetByIdAsync(_seasonId, Arg.Any<CancellationToken>()).Returns(season);

        _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE").Returns(true);

        var handler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _seasonRepository,
            _auditService,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athlete.Id,
            OfferingId: offering.Id,
            TrialId: trial.Id,
            AgeOverrideJustification: "Passed trial with distinction"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        // Over-age from trial is hard blocked!
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AgeIneligibleOverAge");
    }
}
