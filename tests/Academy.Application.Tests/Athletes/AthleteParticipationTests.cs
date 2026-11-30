using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Athletes;

public class AthleteParticipationTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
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
    private readonly ISportsCoreContract _sportsContract =
        AcademyTestDoubles.DefaultSportsContract();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    public AthleteParticipationTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.HasRole("TenantAdmin").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-enrollments.view").Returns(true);
        _currentUser.HasPermission("academy-enrollments.update").Returns(true);
    }

    [Fact]
    public async Task ActivateEnrollment_SynchronizesSportParticipation_ForProgramSport()
    {
        // Arrange
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = _tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            BillingStatus = BillingStatus.Paid,
            Status = EnrollmentStatus.PendingFinance,
            EnrollmentDate = new DateOnly(2026, 11, 10),
        };
        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = _tenantId,
            ProgramId = programId,
            BranchId = _branchId,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = programId,
            TenantId = _tenantId,
            SportId = sportId,
            NameEn = "Youth Football",
        };
        _programRepository.GetByIdAsync(programId, Arg.Any<CancellationToken>()).Returns(program);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = _tenantId,
            AthleteProfileId = profileId,
            FirstNameEn = "Tariq",
            LastNameEn = "Fahad",
            DateOfBirth = new DateOnly(2014, 5, 1),
        };
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        var handler = new ActivateEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            _programRepository,
            _sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAuditService>()
        );

        var command = new ActivateEnrollmentCommand(enrollmentId);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        enrollment.Status.Should().Be(EnrollmentStatus.Active);
        await _sportsContract
            .Received(1)
            .AddSportParticipationAsync(
                _tenantId,
                profileId,
                sportId,
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task WithdrawEnrollment_WhenNoOtherActiveEnrollmentsForSport_EndsSportParticipation()
    {
        // Arrange
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = _tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.Active,
            EnrollmentDate = new DateOnly(2026, 11, 10),
        };
        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = _tenantId,
            ProgramId = programId,
            BranchId = _branchId,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment,
        };
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var program = new AcademyProgram
        {
            Id = programId,
            TenantId = _tenantId,
            SportId = sportId,
            NameEn = "Youth Football",
        };
        _programRepository.GetByIdAsync(programId, Arg.Any<CancellationToken>()).Returns(program);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = _tenantId,
            AthleteProfileId = profileId,
            FirstNameEn = "Tariq",
            LastNameEn = "Fahad",
            DateOfBirth = new DateOnly(2014, 5, 1),
        };
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        // No other active enrollments
        _enrollmentRepository
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult<IReadOnlyList<AcademyEnrollment>>(new List<AcademyEnrollment>())
            );

        var handler = new WithdrawEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _programRepository,
            _sportsContract,
            _unitOfWork,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches()
        );

        var command = new WithdrawEnrollmentCommand(enrollmentId, "Relocating abroad");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        enrollment.Status.Should().Be(EnrollmentStatus.Withdrawn);
        offering.EnrolledCount.Should().Be(4);
        await _sportsContract
            .Received(1)
            .EndSportParticipationAsync(
                _tenantId,
                profileId,
                sportId,
                Arg.Any<CancellationToken>()
            );
    }
}
