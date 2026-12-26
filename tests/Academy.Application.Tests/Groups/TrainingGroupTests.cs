using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using NSubstitute;

namespace Academy.Application.Tests.Groups;

public class TrainingGroupTests
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository = Substitute.For<
        IAcademyRepository<TrainingGroup>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<GroupMembership> _membershipRepository = Substitute.For<
        IAcademyRepository<GroupMembership>
    >();
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository = Substitute.For<
        IAcademyRepository<TrainingGroupCoach>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepository = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IPersonnelDirectoryReader _staffReader =
        Substitute.For<IPersonnelDirectoryReader>();
    private readonly ISportsCoreContract _sportsCoreContract =
        AcademyTestDoubles.DefaultSportsContract();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Guid _sportId = Guid.NewGuid();

    public TrainingGroupTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _staffReader
            .GetActiveBranchIdsByPersonnelAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                (IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>)
                    call.ArgAt<IReadOnlyCollection<Guid>>(1)
                        .ToDictionary(
                            id => id,
                            _ => (IReadOnlySet<Guid>)new HashSet<Guid> { _branchId }
                        )
            );
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            BranchId = _branchId,
            ProgramId = _programId,
            NameEn = "Football U10 Term 1",
            NameAr = "كرة القدم تحت 10",
        };
        _offeringRepository
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            SportId = _sportId,
            NameEn = "Youth Football Curriculum",
        };
        _programRepository.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(program);
    }

    [Fact]
    public async Task CreateTrainingGroup_WithValidDataAndBranchAuth_Succeeds()
    {
        // Arrange
        var handler = new CreateTrainingGroupCommandHandler(
            _groupRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            Substitute.For<IBranchOperationsReader>(),
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new CreateTrainingGroupCommand(
            _offeringId,
            "Lions U10 Squad A",
            "فريق الأسود أ",
            "LIONS-A",
            MaxCapacity: 15,
            MinCapacity: 5,
            ScheduleDescriptionEn: "Mon/Wed 17:00",
            ScheduleDescriptionAr: "الاثنين/الأربعاء 17:00"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.NameEn.Should().Be("Lions U10 Squad A");
        result.Value.MaxCapacity.Should().Be(15);
        result.Value.MinCapacity.Should().Be(5);
        result.Value.ActiveMemberCount.Should().Be(0);
        await _groupRepository
            .Received(1)
            .AddAsync(Arg.Any<TrainingGroup>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignAthleteToGroup_WhenWithinCapacity_Succeeds()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Lions Squad",
            NameAr = "فريق الأسود",
            MaxCapacity = 10,
            ActiveMemberCount = 2,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = _tenantId,
            AthleteId = athleteId,
            OfferingId = _offeringId,
            Status = EnrollmentStatus.Active,
        };
        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Al-Nasser",
            FirstNameAr = "يوسف",
            LastNameAr = "الناصر",
        };
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        _membershipRepository
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<GroupMembership>());

        var handler = new AssignAthleteToGroupCommandHandler(
            _groupRepository,
            _enrollmentRepository,
            _athleteRepository,
            _membershipRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignAthleteToGroupCommand(groupId, enrollmentId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.GroupId.Should().Be(groupId);
        result.Value.AthleteNameEn.Should().Be("Yousef Al-Nasser");
        group.ActiveMemberCount.Should().Be(3);
        await _membershipRepository
            .Received(1)
            .AddAsync(Arg.Any<GroupMembership>(), Arg.Any<CancellationToken>());
        _groupRepository.Received(1).Update(group);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignAthleteToGroup_WhenAtMaxCapacity_ReturnsConflict()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            MaxCapacity = 5,
            ActiveMemberCount = 5, // Full
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var handler = new AssignAthleteToGroupCommandHandler(
            _groupRepository,
            _enrollmentRepository,
            _athleteRepository,
            _membershipRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignAthleteToGroupCommand(groupId, enrollmentId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CapacityExceeded");
        result.Error.Message.Should().Contain("Please join the waitlist");
        group.ActiveMemberCount.Should().Be(5);
    }

    [Fact]
    public async Task AssignAthleteToGroup_WhenAthleteAlreadyActiveInGroup_ReturnsConflict()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            MaxCapacity = 10,
            ActiveMemberCount = 1,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = _tenantId,
            AthleteId = athleteId,
            OfferingId = _offeringId,
            Status = EnrollmentStatus.Active,
        };
        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Al-Nasser",
        };
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        // Active membership already exists for this athlete in this group
        var existingMembership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = groupId,
            AthleteId = athleteId,
            EnrollmentId = enrollmentId,
            Status = GroupMembershipStatus.Active,
        };
        _membershipRepository
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<GroupMembership> { existingMembership });
        _membershipRepository
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<GroupMembership, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<GroupMembership> { existingMembership });

        var handler = new AssignAthleteToGroupCommandHandler(
            _groupRepository,
            _enrollmentRepository,
            _athleteRepository,
            _membershipRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignAthleteToGroupCommand(groupId, enrollmentId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Conflict");
        result.Error.Message.Should().Contain("already has an active membership");
        group.ActiveMemberCount.Should().Be(1); // Unchanged
    }

    [Fact]
    public async Task TransferAthleteGroup_WhenValidAndCapacityAvailable_AtomicallyTransitionsMembership()
    {
        // Arrange
        var currentGroupId = Guid.NewGuid();
        var targetGroupId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var currentGroup = new TrainingGroup
        {
            Id = currentGroupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            NameEn = "Group A",
            MaxCapacity = 10,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(currentGroupId, Arg.Any<CancellationToken>())
            .Returns(currentGroup);

        var targetGroup = new TrainingGroup
        {
            Id = targetGroupId,
            TenantId = _tenantId,
            OfferingId = _offeringId, // Same offering
            NameEn = "Group B",
            MaxCapacity = 10,
            ActiveMemberCount = 3,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(targetGroupId, Arg.Any<CancellationToken>())
            .Returns(targetGroup);

        var currentMembership = new GroupMembership
        {
            Id = membershipId,
            TenantId = _tenantId,
            GroupId = currentGroupId,
            EnrollmentId = enrollmentId,
            AthleteId = athleteId,
            StartDate = new DateOnly(2026, 9, 1),
            Status = GroupMembershipStatus.Active,
        };
        _membershipRepository
            .GetByIdAsync(membershipId, Arg.Any<CancellationToken>())
            .Returns(currentMembership);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = _tenantId,
            FirstNameEn = "Tariq",
            LastNameEn = "Mansour",
        };
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        var handler = new TransferAthleteGroupCommandHandler(
            _groupRepository,
            _membershipRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new TransferAthleteGroupCommand(
            membershipId,
            targetGroupId,
            "Coach promotion based on technical assessment"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.GroupId.Should().Be(targetGroupId);
        currentMembership.Status.Should().Be(GroupMembershipStatus.Transferred);
        currentMembership
            .TransferReason.Should()
            .Be("Coach promotion based on technical assessment");
        currentGroup.ActiveMemberCount.Should().Be(4); // Decremented
        targetGroup.ActiveMemberCount.Should().Be(4); // Incremented

        _membershipRepository.Received(1).Update(currentMembership);
        _groupRepository.Received(1).Update(currentGroup);
        await _membershipRepository
            .Received(1)
            .AddAsync(Arg.Any<GroupMembership>(), Arg.Any<CancellationToken>());
        _groupRepository.Received(1).Update(targetGroup);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransferAthleteGroup_WhenTargetGroupAtMaxCapacity_ReturnsConflict()
    {
        // Arrange
        var currentGroupId = Guid.NewGuid();
        var targetGroupId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();

        var currentGroup = new TrainingGroup
        {
            Id = currentGroupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            ActiveMemberCount = 5,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(currentGroupId, Arg.Any<CancellationToken>())
            .Returns(currentGroup);

        var targetGroup = new TrainingGroup
        {
            Id = targetGroupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            MaxCapacity = 8,
            ActiveMemberCount = 8, // Full
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository
            .GetByIdAsync(targetGroupId, Arg.Any<CancellationToken>())
            .Returns(targetGroup);

        var currentMembership = new GroupMembership
        {
            Id = membershipId,
            TenantId = _tenantId,
            GroupId = currentGroupId,
            Status = GroupMembershipStatus.Active,
        };
        _membershipRepository
            .GetByIdAsync(membershipId, Arg.Any<CancellationToken>())
            .Returns(currentMembership);

        var handler = new TransferAthleteGroupCommandHandler(
            _groupRepository,
            _membershipRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            Substitute.For<IAcademyRepository<AcademySeason>>(),
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new TransferAthleteGroupCommand(
            membershipId,
            targetGroupId,
            "Schedule conflict"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CapacityExceeded");
        result.Error.Message.Should().Contain("Please join the waitlist");
    }

    [Fact]
    public async Task AssignGroupCoach_WhenStaffQualifiedInSportsCore_Succeeds()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        _staffReader
            .GetByIdAsync(_tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        staffMemberId,
                        _tenantId,
                        "Coach Ziyad",
                        "ziyad@scripe.com",
                        true,
                        PersonnelSource.Hrms
                    )
                )
            );

        _sportsCoreContract
            .IsCoachQualifiedForSportAsync(
                _tenantId,
                staffMemberId,
                _sportId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(true)));

        _coachRepository
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<TrainingGroupCoach>());

        var handler = new AssignGroupCoachCommandHandler(
            _groupRepository,
            _coachRepository,
            _offeringRepository,
            _programRepository,
            _staffReader,
            _sportsCoreContract,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignGroupCoachCommand(groupId, staffMemberId, GroupCoachRole.HeadCoach);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.StaffMemberId.Should().Be(staffMemberId);
        result.Value.StaffFullName.Should().Be("Coach Ziyad");
        result.Value.Role.Should().Be("HeadCoach");
        await _coachRepository
            .Received(1)
            .AddAsync(Arg.Any<TrainingGroupCoach>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignGroupCoach_WhenCoachNotQualifiedInSportsCore_ReturnsValidationFailure()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        _staffReader
            .GetByIdAsync(_tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        staffMemberId,
                        _tenantId,
                        "Staff Member",
                        "staff@scripe.com",
                        true,
                        PersonnelSource.Hrms
                    )
                )
            );

        // Not qualified in SportsCore for this sport
        _sportsCoreContract
            .IsCoachQualifiedForSportAsync(
                _tenantId,
                staffMemberId,
                _sportId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(false)));

        var handler = new AssignGroupCoachCommandHandler(
            _groupRepository,
            _coachRepository,
            _offeringRepository,
            _programRepository,
            _staffReader,
            _sportsCoreContract,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignGroupCoachCommand(
            groupId,
            staffMemberId,
            GroupCoachRole.AssistantCoach
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Validation");
        result.Error.Message.Should().Contain("valid SportsCore qualification or license");
    }

    [Fact]
    public async Task AssignGroupCoach_WhenCoachLicenseIsExpired_ReturnsValidationFailure()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        _staffReader
            .GetByIdAsync(_tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        staffMemberId,
                        _tenantId,
                        "Coach Expired",
                        "expired@scripe.com",
                        true,
                        PersonnelSource.Hrms
                    )
                )
            );

        // SportsCore returns false because license is expired
        _sportsCoreContract
            .IsCoachQualifiedForSportAsync(
                _tenantId,
                staffMemberId,
                _sportId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(false)));

        var handler = new AssignGroupCoachCommandHandler(
            _groupRepository,
            _coachRepository,
            _offeringRepository,
            _programRepository,
            _staffReader,
            _sportsCoreContract,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignGroupCoachCommand(groupId, staffMemberId, GroupCoachRole.HeadCoach);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.Validation");
        result.Error.Message.Should().Contain("valid SportsCore qualification or license");
    }

    [Fact]
    public async Task AssignGroupCoach_WhenStaffNotFoundInHRMS_ReturnsNotFound()
    {
        // Arrange
        var groupId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();

        var group = new TrainingGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            OfferingId = _offeringId,
            Status = TrainingGroupStatus.Active,
        };
        _groupRepository.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        _staffReader
            .GetByIdAsync(_tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<PersonnelSummary>(Error.NotFound("Staff member not found.")));

        var handler = new AssignGroupCoachCommandHandler(
            _groupRepository,
            _coachRepository,
            _offeringRepository,
            _programRepository,
            _staffReader,
            _sportsCoreContract,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new AssignGroupCoachCommand(groupId, staffMemberId, GroupCoachRole.HeadCoach);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Error.NotFound");
    }
}
