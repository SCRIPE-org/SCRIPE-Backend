using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;

namespace Academy.Application.Tests.Enrollments;

public class DbUpdateConcurrencyException : Exception
{
    public DbUpdateConcurrencyException(string message)
        : base(message) { }
}

public class EnrollmentAndTrialTests
{
    private readonly IAcademyRepository<AcademyTrial> _trialRepository = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly ICatalogPricingContract _pricingContract =
        Substitute.For<ICatalogPricingContract>();
    private readonly IFinanceContract _financeContract = Substitute.For<IFinanceContract>();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly RequestTrialCommandHandler _requestTrialHandler;
    private readonly SubmitTrialEvaluationCommandHandler _evaluationHandler;
    private readonly DecideTrialCommandHandler _decideTrialHandler;
    private readonly CreateGovernedEnrollmentCommandHandler _enrollmentHandler;
    private readonly HandoffEnrollmentToFinanceCommandHandler _financeHandoffHandler;
    private readonly ActivateEnrollmentCommandHandler _activateEnrollmentHandler;
    private readonly GetEnrollmentsQueryHandler _getEnrollmentsHandler;
    private readonly GetTrialsQueryHandler _getTrialsHandler;

    public EnrollmentAndTrialTests()
    {
        _currentUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        _currentUser.HasRole("TenantUser").Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);
        _currentUser.HasPermission("academy-programs.create").Returns(true);
        _currentUser.HasPermission("academy-enrollments.commercial-override").Returns(true);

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
                            ci.ArgAt<Guid?>(1) ?? Guid.NewGuid(),
                            ci.ArgAt<Guid>(2),
                            ci.ArgAt<Guid>(3),
                            ci.ArgAt<decimal?>(5) ?? 1000m,
                            ci.ArgAt<string>(4),
                            DateTime.UtcNow.AddDays(7),
                            true
                        )
                    )
                )
            );

        _financeContract
            .CreateEnrollmentInvoiceAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<decimal>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new FinanceInvoiceSummaryDto(
                            Guid.NewGuid(),
                            $"INV-{DateTime.UtcNow:yyyyMMdd}-0001",
                            "Issued",
                            ci.ArgAt<decimal>(4),
                            ci.ArgAt<string>(5),
                            ci.ArgAt<Guid>(2),
                            ci.ArgAt<Guid>(3),
                            ci.ArgAt<string>(7),
                            DateTime.UtcNow
                        )
                    )
                )
            );

        var scopeResolver = AcademyTestDoubles.AllowAllBranches();
        var scopeGuard = AcademyTestDoubles.UnrestrictedScopeGuard();
        var sportsContract = AcademyTestDoubles.DefaultSportsContract();
        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        var seasonRepo = Substitute.For<IAcademyRepository<AcademySeason>>();
        var auditService = Substitute.For<IAuditService>();
        var idEncryption = AcademyTestDoubles.PassthroughIdEncryption();

        _requestTrialHandler = new RequestTrialCommandHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            scopeResolver
        );

        _evaluationHandler = new SubmitTrialEvaluationCommandHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            programRepo,
            sportsContract,
            scopeResolver,
            scopeGuard
        );

        _decideTrialHandler = new DecideTrialCommandHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            scopeResolver
        );

        _enrollmentHandler = new CreateGovernedEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _trialRepository,
            _pricingContract,
            _unitOfWork,
            _currentUser,
            programRepo,
            seasonRepo,
            auditService,
            scopeResolver
        );

        _financeHandoffHandler = new HandoffEnrollmentToFinanceCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _financeContract,
            _unitOfWork,
            _currentUser,
            scopeResolver
        );

        _activateEnrollmentHandler = new ActivateEnrollmentCommandHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _unitOfWork,
            _currentUser,
            programRepo,
            sportsContract,
            scopeResolver,
            auditService
        );

        _getEnrollmentsHandler = new GetEnrollmentsQueryHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            scopeResolver,
            scopeGuard
        );

        _getTrialsHandler = new GetTrialsQueryHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            programRepo,
            sportsContract,
            scopeResolver,
            scopeGuard,
            idEncryption
        );
    }

    [Fact]
    public async Task RequestTrial_WithValidAthleteAndOffering_Succeeds()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            Status = "Active",
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Football Junior Academy",
            NameAr = "أكاديمية كرة القدم للناشئين",
            MaxCapacity = 20,
            EnrolledCount = 5,
            Status = OfferingStatus.OpenForEnrollment,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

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
        await _trialRepository
            .Received(1)
            .AddAsync(Arg.Any<AcademyTrial>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitTrialEvaluation_ByCoach_RecordsTechnicalScoresAndRecommendation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var coachId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(coachId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            ScheduledDate = new DateOnly(2026, 11, 1),
            Status = TrialStatus.Scheduled,
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };

        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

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
    public async Task DecideTrial_ByUser_AcceptsTrial()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var coachId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(userId);

        var trial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = TrialStatus.Evaluated,
            EvaluatingCoachId = coachId, // Coach key satisfied (P1-01)
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };

        _trialRepository.GetByIdAsync(trialId, Arg.Any<CancellationToken>()).Returns(trial);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        var command = new DecideTrialCommand(
            TrialId: trialId,
            Approved: true,
            Waitlisted: false,
            UserDecisionNotes: "Approved for full term intake"
        );

        // Act
        var result = await _decideTrialHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Accepted");
        result.Value.DecidedBy.Should().Be(userId);
        _trialRepository.Received(1).Update(trial);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DecideTrial_WithoutPriorEvaluation_FailsWithEvaluationRequired()
    {
        // Arrange: Attempting operational approval without prior coach evaluation (P1-01 Two-Key Invariant)
        var tenantId = Guid.NewGuid();
        var trialId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(userId);

        var unevaluatedTrial = new AcademyTrial
        {
            Id = trialId,
            TenantId = tenantId,
            AthleteId = Guid.NewGuid(),
            OfferingId = offeringId,
            Status = TrialStatus.Scheduled, // Not evaluated!
            EvaluatingCoachId = null,
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        _trialRepository
            .GetByIdAsync(trialId, Arg.Any<CancellationToken>())
            .Returns(unevaluatedTrial);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var command = new DecideTrialCommand(
            TrialId: trialId,
            Approved: true,
            Waitlisted: false,
            UserDecisionNotes: "Premature approval attempt"
        );

        // Act
        var result = await _decideTrialHandler.Handle(command, CancellationToken.None);

        // Assert: Must reject closed with EvaluationRequired
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("EvaluationRequired");
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WithAvailableCapacity_AtomicallyReservesSeat()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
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
            Status = "Active",
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy Term 1",
            NameAr = "الفصل الأول للناشئين",
            MaxCapacity = 15,
            EnrolledCount = 14, // Exactly 1 seat left!
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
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
        result.Value.Status.Should().Be("PendingFinance"); // P1-01: Pending finance until invoiced/paid
        offering.EnrolledCount.Should().Be(15); // Seat atomically reserved!
        _offeringRepository.Received(1).Update(offering);
        await _enrollmentRepository
            .Received(1)
            .AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WithAlteredClientPrice_FailsClosed()
    {
        // Arrange: Client submits an altered price that does not match CatalogPricing (P0-03)
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            MaxCapacity = 20,
            EnrolledCount = 5,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());

        // Catalog rejects altered price
        _pricingContract
            .ValidateOrResolveQuoteAsync(
                tenantId,
                Arg.Any<Guid?>(),
                offeringId,
                Arg.Any<Guid>(),
                "SAR",
                500m,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<CatalogQuoteValidationDto>(
                    Error.Validation(
                        "PriceMismatch",
                        "Client submitted price 500.00 SAR does not match catalog price 1500.00 SAR."
                    )
                )
            );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: Guid.NewGuid(),
            PriceAmount: 500m, // Tampered client price!
            PriceCurrency: "SAR"
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert: Must fail-closed and reject the enrollment
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("PriceMismatch");
        await _enrollmentRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WithExpiredQuote_FailsClosed()
    {
        // Arrange: Client submits an expired quote (P0-03)
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            MaxCapacity = 20,
            EnrolledCount = 5,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());

        // Catalog rejects expired quote
        _pricingContract
            .ValidateOrResolveQuoteAsync(
                tenantId,
                Arg.Any<Guid?>(),
                offeringId,
                Arg.Any<Guid>(),
                "SAR",
                1250m,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<CatalogQuoteValidationDto>(
                    Error.Validation("QuoteExpired", "Price quote has expired.")
                )
            );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: Guid.NewGuid(),
            PriceAmount: 1250m,
            PriceCurrency: "SAR"
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("QuoteExpired");
        await _enrollmentRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WhenDbUpdateConcurrencyException_FailsWithCapacityConflict()
    {
        // Arrange: Simultaneous competition for last seat causes database row version collision (P0-04)
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            MaxCapacity = 10,
            EnrolledCount = 9,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);
        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());

        // Simulate optimistic concurrency collision on SaveChangesAsync
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ =>
                throw new DbUpdateConcurrencyException(
                    "RowVersion mismatch during simultaneous seat claim."
                )
            );

        var command = new CreateGovernedEnrollmentCommand(
            AthleteId: athleteId,
            OfferingId: offeringId,
            CatalogPriceId: null,
            PriceAmount: 1000m
        );

        // Act
        var result = await _enrollmentHandler.Handle(command, CancellationToken.None);

        // Assert: Must return CapacityConflict with retry instruction
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CapacityConflict");
    }

    [Fact]
    public async Task CreateGovernedEnrollment_WhenOfferingIsFull_FailsClosedWithCapacityError()
    {
        // Arrange: Offering is completely full (EnrolledCount == MaxCapacity)
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };

        var fullOffering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy Term 1",
            MaxCapacity = 15,
            EnrolledCount = 15, // ZERO seats left!
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(fullOffering);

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
        result.Error.Code.Should().Be("CapacityExceeded");
        fullOffering.EnrolledCount.Should().Be(15); // Remains unchanged
        await _enrollmentRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AcademyEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateGovernedEnrollment_DuplicateActiveEnrollment_FailsClosedWithConflict()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            MaxCapacity = 20,
            EnrolledCount = 5,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        // Pre-existing active enrollment
        var existing = new List<AcademyEnrollment>
        {
            new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AthleteId = athleteId,
                OfferingId = offeringId,
                Status = EnrollmentStatus.Active,
            },
        };
        _enrollmentRepository
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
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
        result.Error.Code.Should().Be("DuplicateEnrollment");
    }

    [Fact]
    public async Task HandoffEnrollmentToFinance_InvokesFinanceContractAndSetsInvoicedBillingStatus()
    {
        // Arrange (P0-02 Finance Integration Truth)
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var athleteContactId = Guid.NewGuid();
        var guardianContactId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            ContactId = athleteContactId,
            GuardianContactId = guardianContactId,
            Status = "Active",
        };

        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Football Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Unbilled,
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        _financeContract
            .CreateEnrollmentInvoiceAsync(
                tenantId,
                enrollmentId,
                athleteContactId,
                guardianContactId,
                1500m,
                "SAR",
                "Academy Enrollment - Football Junior Academy",
                $"ACADEMY-ENROLL-{enrollmentId:N}",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new FinanceInvoiceSummaryDto(
                        Guid.NewGuid(),
                        "INV-20261028-9999",
                        "Issued",
                        1500m,
                        "SAR",
                        athleteContactId,
                        guardianContactId,
                        $"ACADEMY-ENROLL-{enrollmentId:N}",
                        DateTime.UtcNow
                    )
                )
            );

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
        result.Value.Status.Should().Be("PendingFinance"); // P0-02/P1-01: Does NOT activate immediately!
        await _financeContract
            .Received(1)
            .CreateEnrollmentInvoiceAsync(
                Arg.Is<Guid>(g => g == tenantId),
                Arg.Is<Guid>(g => g == enrollmentId),
                Arg.Is<Guid>(g => g == athleteContactId),
                Arg.Is<Guid>(g => g == guardianContactId),
                Arg.Is<decimal>(d => d == 1500m),
                Arg.Is<string>(s => s == "SAR"),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        _enrollmentRepository.Received(1).Update(enrollment);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActivateEnrollment_WhenPaid_TransitionsToActive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Paid, // Paid in full
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        // Act
        var result = await _activateEnrollmentHandler.Handle(
            new ActivateEnrollmentCommand(enrollmentId),
            CancellationToken.None
        );

        // Assert: Transitions to Active
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Active");
        _enrollmentRepository.Received(1).Update(enrollment);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActivateEnrollment_WhenWaived_TransitionsToActive()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Waived, // 100% scholarship waiver
            PriceAmount = 0m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        // Act
        var result = await _activateEnrollmentHandler.Handle(
            new ActivateEnrollmentCommand(enrollmentId),
            CancellationToken.None
        );

        // Assert: Transitions to Active
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Active");
    }

    [Fact]
    public async Task ActivateEnrollment_WhenInvoicedWithoutOverride_FailsClosedWithCommercialExceptionRequired()
    {
        // Arrange: Invoiced but not yet paid, no override submitted
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Invoiced,
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        // Act: Attempt activation without reason or justification
        var result = await _activateEnrollmentHandler.Handle(
            new ActivateEnrollmentCommand(enrollmentId),
            CancellationToken.None
        );

        // Assert: Equating Invoiced with Paid is strictly rejected fail-closed
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CommercialExceptionRequired");
    }

    [Fact]
    public async Task ActivateEnrollment_WhenInvoicedWithAuthorizedCommercialOverride_TransitionsToActiveAndAppendsAuditNote()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("academy-enrollments.commercial-override").Returns(true);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Invoiced,
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
            Notes = "Initial intake",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var command = new ActivateEnrollmentCommand(
            EnrollmentId: enrollmentId,
            Notes: "Priority squad placement",
            CommercialExceptionReason: "Approved 30-day deferred credit agreement",
            CommercialExceptionJustification: "Authorized by Academy Director as per policy SEC-09"
        );

        // Act
        var result = await _activateEnrollmentHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Active");
        enrollment.Notes.Should().Contain("COMMERCIAL-OVERRIDE");
        enrollment.Notes.Should().Contain("Approved 30-day deferred credit agreement");
        enrollment.Notes.Should().Contain("Priority squad placement");
    }

    [Fact]
    public async Task ActivateEnrollment_WhenInvoicedWithOverrideMissingPermission_FailsForbidden()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.HasPermission("academy-enrollments.commercial-override").Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Invoiced,
            PriceAmount = 1500m,
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        var command = new ActivateEnrollmentCommand(
            EnrollmentId: enrollmentId,
            CommercialExceptionReason: "Deferred credit",
            CommercialExceptionJustification: "Coach requested bypass"
        );

        // Act
        var result = await _activateEnrollmentHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CommercialOverrideDenied");
    }

    [Fact]
    public async Task ActivateEnrollment_WhenStillUnbilled_FailsClosedWithPaymentRequired()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
        };
        var offering = new ProgramOffering
        {
            Id = offeringId,
            TenantId = tenantId,
            BranchId = branchId,
            NameEn = "Junior Academy",
        };

        var unbilledEnrollment = new AcademyEnrollment
        {
            Id = enrollmentId,
            TenantId = tenantId,
            AthleteId = athleteId,
            OfferingId = offeringId,
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Unbilled, // Still Unbilled!
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepository
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(unbilledEnrollment);
        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offering);

        // Act
        var result = await _activateEnrollmentHandler.Handle(
            new ActivateEnrollmentCommand(enrollmentId),
            CancellationToken.None
        );

        // Assert: Rejects activation
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("UnbilledEnrollment");
    }

    [Fact]
    public async Task GetEnrollments_WhenCallerCannotAccessBranch_ReturnsForbidden()
    {
        // Arrange (P0-05 Resource Scope Enforcement)
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantUser").Returns(false);
        _currentUser.IsSuperUser.Returns(false);
        // Stripping managerial permissions so branch evaluator checks specific branch grants
        _currentUser.HasPermission("academy-overview.view").Returns(false);
        _currentUser.HasPermission("academy-programs.manage").Returns(false);
        _currentUser.HasPermission("academy-programs.create").Returns(false);

        // Act
        var deniedEnrollmentsHandler = new GetEnrollmentsQueryHandler(
            _enrollmentRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            AcademyTestDoubles.SingleBranchScope(Guid.NewGuid()),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );
        var result = await deniedEnrollmentsHandler.Handle(
            new GetEnrollmentsQuery(BranchId: branchId),
            CancellationToken.None
        );

        // Assert: Fail closed with Forbidden
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.Forbidden");
    }

    [Fact]
    public async Task GetTrials_WhenCallerCannotAccessBranch_ReturnsForbidden()
    {
        // Arrange (P0-05 Resource Scope Enforcement)
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasRole("TenantUser").Returns(false);
        _currentUser.IsSuperUser.Returns(false);
        // Stripping managerial permissions
        _currentUser.HasPermission("academy-overview.view").Returns(false);
        _currentUser.HasPermission("academy-programs.manage").Returns(false);
        _currentUser.HasPermission("academy-programs.create").Returns(false);

        // Act
        var deniedTrialsHandler = new GetTrialsQueryHandler(
            _trialRepository,
            _athleteRepository,
            _offeringRepository,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.DefaultSportsContract(),
            AcademyTestDoubles.SingleBranchScope(Guid.NewGuid()),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );
        var result = await deniedTrialsHandler.Handle(
            new GetTrialsQuery(BranchId: branchId),
            CancellationToken.None
        );

        // Assert: Fail closed with Forbidden
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.Forbidden");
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
        _currentUser.CanAccessTenant(callerTenantId).Returns(true);
        _currentUser.CanAccessTenant(otherTenantId).Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = callerTenantId,
            Status = "Active",
        };
        var offeringFromOtherTenant = new ProgramOffering
        {
            Id = offeringId,
            TenantId = otherTenantId,
            MaxCapacity = 20,
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _offeringRepository
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(offeringFromOtherTenant);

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
