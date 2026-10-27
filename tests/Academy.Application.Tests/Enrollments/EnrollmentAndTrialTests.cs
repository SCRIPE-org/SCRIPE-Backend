using Core.Application.Abstractions;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using NSubstitute;
using AwesomeAssertions;
using System.Linq.Expressions;

namespace Academy.Application.Tests.Enrollments;

public class EnrollmentAndTrialTests
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<IAcademyRepository<AcademyTrial>>();
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<IAcademyRepository<AcademyAthlete>>();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<IAcademyRepository<ProgramOffering>>();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly RequestTrialCommandHandler _requestTrialHandler;
    private readonly SubmitTrialEvaluationCommandHandler _evaluationHandler;
    private readonly DecideTrialCommandHandler _decideTrialHandler;
    private readonly CreateGovernedEnrollmentCommandHandler _enrollmentHandler;
    private readonly HandoffEnrollmentToFinanceCommandHandler _financeHandoffHandler;

    public EnrollmentAndTrialTests()
    {
        _requestTrialHandler = new RequestTrialCommandHandler(
            _trialRepository, _athleteRepository, _offeringRepository, _unitOfWork, _currentUser);

        _evaluationHandler = new SubmitTrialEvaluationCommandHandler(
            _trialRepository, _athleteRepository, _offeringRepository, _unitOfWork, _currentUser);

        _decideTrialHandler = new DecideTrialCommandHandler(
            _trialRepository, _athleteRepository, _offeringRepository, _unitOfWork, _currentUser);

        _enrollmentHandler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _unitOfWork, _currentUser);

        _financeHandoffHandler = new HandoffEnrollmentToFinanceCommandHandler(
            _enrollmentRepository, _athleteRepository, _offeringRepository, _unitOfWork, _currentUser);
    }

    [Fact]
    public async Task RequestTrial_WithValidAthleteAndOffering_Succeeds()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            Status = "Active"
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            NameEn = "Football Junior Academy",
            NameAr = "أكاديمية كرة القدم للناشئين",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        var command = new RequestTrialCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            ScheduledDate: new DateOnly(2026, 11, 1),
            ScheduledTime: "16:00"
        );

        // Act
        var result = await _requestTrialHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Status.Should().Be("Scheduled");
        await _trialRepository.Received(1).AddAsync(Arg.Any<AcademyTrial>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitTrialEvaluation_ByCoach_RecordsTechnicalScoresAndRecommendation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var coachId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(coachId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            ScheduledDate = new DateOnly(2026, 11, 1),
            Status = TrialStatus.Scheduled
        };

        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);

        var command = new SubmitTrialEvaluationCommand(
            TrialId: trialId,
            TechnicalRecommendation: "Recommended for Intermediate Level",
            RecommendedLevel: ProgramLevel.Intermediate,
            TechnicalScore: 8,
            TechnicalNotes: "Excellent ball control and tactical awareness"
        );

        // Act
        var result = await _evaluationHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Evaluated");
        result.Value.TechnicalScore.Should().Be(8);
        result.Value.TechnicalRecommendation.Should().Be("Recommended for Intermediate Level");
        result.Value.EvaluatingCoachId.Should().Be(coachId);
        _trialRepository.Received(1).Update(trial);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DecideTrial_ByAdmin_AcceptsTrial()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(adminId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            Status = TrialStatus.Evaluated
        };

        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);

        var command = new DecideTrialCommand(
            TrialId: trialId,
            Approved: true,
            Waitlisted: false,
            AdminDecisionNotes: "Approved for full term intake"
        );

        // Act
        var result = await _decideTrialHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Accepted");
        result.Value.DecidedBy.Should().Be(adminId);
        _trialRepository.Received(1).Update(trial);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WithAvailableCapacity_AtomicallyReservesSeat()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var catalogPriceId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            Status = "Active"
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            NameEn = "Junior Academy Term 1",
            NameAr = "الفصل الأول للناشئين",
            MaxCapacity = 15,
            EnrolledCount = 14 // Exactly 1 seat left!
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);
        _enrollmentRepository.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<AcademyEnrollment>());

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: catalogPriceId,
            PriceAmount: 1250.00m,
            PriceCurrency: "SAR",
            Notes: "Early bird seasonal registration"
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.PriceAmount.Should().Be(1250.00m);
        result.Value.PriceCurrency.Should().Be("SAR");
        result.Value.BillingStatus.Should().Be("Unbilled");
        offering.EnrolledCount.Should().Be(15); // Seat atomically reserved!
        _offeringRepository.Received(1).Update(offering);
        await _enrollmentRepository.Received(1).AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WhenOfferingIsFull_FailsClosedWithCapacityError()
    {
        // Arrange: Offering is completely full (EnrolledCount == MaxCapacity)
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active"
        };

        var fullOffering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            NameEn = "Junior Academy Term 1",
            MaxCapacity = 15,
            EnrolledCount = 15 // ZERO seats left!
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(fullOffering);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: null,
            PriceAmount: 1000m
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert: Atomic capacity rejection fail-closed
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Capacity");
        fullOffering.EnrolledCount.Should().Be(15); // Remains unchanged
        await _enrollmentRepository.DidNotReceive().AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_DuplicateActiveEnrollment_FailsClosedWithConflict()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete { Id = athleteId, TenantId = tenantId, Status = "Active" };
        var offering = new ProgramOffering { Id = offeringId, TenantId = tenantId, MaxCapacity = 20, EnrolledCount = 5 };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);

        // Pre-existing active enrollment
        var existing = new List<AcademyEnrollment>
        {
            new AcademyEnrollment { Id = Guid.NewGuid(), TenantId = tenantId, AthleteId = athleteId, OfferingId = offeringId, Status = EnrollmentStatus.Active }
        };
        _enrollmentRepository.FindAsync(Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(existing);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: null,
            PriceAmount: 1000m
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert: Rejects duplicate active enrollment
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.Conflict");
    }

    [Fact]
    public async Task HandoffEnrollmentToFinance_GeneratesInvoiceReferenceAndSetsInvoicedBillingStatus()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Unbilled,
            PriceAmount = 1500m,
            PriceCurrency = "SAR"
        };

        _enrollmentRepository.GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>()).Returns(enrollment);

        var command = new HandoffEnrollmentToFinanceCommand(
            EnrollmentId: enrollmentId,
            Notes: "Processed for monthly invoice handoff"
        );

        // Act
        var result = await _financeHandoffHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.BillingStatus.Should().Be("Invoiced");
        result.Value.FinanceInvoiceReference.Should().StartWith("INV-");
        _enrollmentRepository.Received(1).Update(enrollment);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrossTenantTrialOrEnrollment_FailsClosedWithNotFound()
    {
        // Arrange: Caller has tenant A, offering belongs to tenant B
        var callerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();

        _currentUser.TenantId.Returns(callerTenantId);

        var athlete = new AcademyAthlete { Id = athleteId, TenantId = callerTenantId, Status = "Active" };
        var offeringFromOtherTenant = new ProgramOffering { Id = offeringId, TenantId = otherTenantId, MaxCapacity = 20 };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offeringFromOtherTenant);

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: null,
            PriceAmount: 1000m
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.NotFound");
    }
}
