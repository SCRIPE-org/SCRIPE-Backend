using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Athletes;

public class AthleteTests
{
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ISportsCoreContract _sportsContract =
        AcademyTestDoubles.DefaultSportsContract();
    private readonly IContactsContract _contactContract = Substitute.For<IContactsContract>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IAthleteNumberGenerator _numberGenerator =
        Substitute.For<IAthleteNumberGenerator>();

    private readonly RegisterChildAthleteCommandHandler _registerChildHandler;
    private readonly RegisterAdultAthleteCommandHandler _registerAdultHandler;
    private readonly LinkSiblingAthleteCommandHandler _linkSiblingHandler;
    private readonly AddAthleteSportParticipationCommandHandler _addParticipationHandler;
    private readonly GetAthletesQueryHandler _getAthletesHandler;
    private readonly GetAthleteByIdQueryHandler _getAthleteByIdHandler;

    public AthleteTests()
    {
        _contactContract
            .GetOrCreatePersonContactAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly?>(),
                Arg.Any<bool>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(Guid.NewGuid())));

        _contactContract
            .EnsureGuardianRelationshipAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new CanonicalGuardianLinkDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(2),
                            "Guardian"
                        )
                    )
                )
            );

        _contactContract
            .GetPersonByContactIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Task.FromResult(
                    Result.Success<CanonicalPersonContactDto?>(
                        new CanonicalPersonContactDto(
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(0),
                            "Guardian Person",
                            null,
                            null,
                            null,
                            false,
                            null,
                            null
                        )
                    )
                )
            );

        _sportsContract
            .GetOrCreateAthleteProfileAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new AthleteProfileDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(0),
                            true,
                            Array.Empty<AthleteSportParticipationDto>()
                        )
                    )
                )
            );

        _numberGenerator
            .NextAthleteNumberAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("ACA-2026-00001"));

        var featureChecker = AcademyTestDoubles.EnabledFeatures();
        var scopeResolver = AcademyTestDoubles.AllowAllBranches();
        var tenantInfoResolver = AcademyTestDoubles.DefaultTenantInfoResolver();
        var safeguardingEvaluator = AcademyTestDoubles.NoOpContextualEvaluator();
        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        var membershipRepo = Substitute.For<IAcademyRepository<GroupMembership>>();
        var scopeGuard = AcademyTestDoubles.UnrestrictedScopeGuard();

        _registerChildHandler = new RegisterChildAthleteCommandHandler(
            _athleteRepository,
            _unitOfWork,
            _sportsContract,
            _contactContract,
            _numberGenerator,
            _currentUser,
            _localizer,
            featureChecker,
            scopeResolver,
            tenantInfoResolver,
            safeguardingEvaluator
        );

        _registerAdultHandler = new RegisterAdultAthleteCommandHandler(
            _athleteRepository,
            _unitOfWork,
            _sportsContract,
            _contactContract,
            _numberGenerator,
            _currentUser,
            featureChecker,
            scopeResolver,
            tenantInfoResolver
        );

        _linkSiblingHandler = new LinkSiblingAthleteCommandHandler(
            _athleteRepository,
            _unitOfWork,
            _sportsContract,
            _contactContract,
            _numberGenerator,
            _currentUser,
            featureChecker,
            scopeResolver,
            tenantInfoResolver,
            safeguardingEvaluator
        );

        _addParticipationHandler = new AddAthleteSportParticipationCommandHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            scopeResolver
        );

        _getAthletesHandler = new GetAthletesQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            enrollmentRepo,
            offeringRepo,
            programRepo,
            scopeResolver,
            scopeGuard,
            membershipRepo
        );

        _getAthleteByIdHandler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            enrollmentRepo,
            offeringRepo,
            programRepo,
            scopeResolver,
            scopeGuard
        );
    }

    [Fact]
    public async Task RegisterChildAthlete_WithValidData_CreatesAthleteAndSportsProfile()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        var childContactId = Guid.NewGuid();
        var guardianContactId = Guid.NewGuid();

        _contactContract
            .GetOrCreatePersonContactAsync(
                tenantId,
                Arg.Is<string>(s => s.Contains("Leo")),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly?>(),
                true,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(childContactId));

        _contactContract
            .GetOrCreatePersonContactAsync(
                tenantId,
                Arg.Is<string>(s => s.Contains("Jorge")),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly?>(),
                false,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(guardianContactId));

        _contactContract
            .EnsureGuardianRelationshipAsync(
                tenantId,
                guardianContactId,
                childContactId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CanonicalGuardianLinkDto(
                        Guid.NewGuid(),
                        guardianContactId,
                        childContactId,
                        "Guardian"
                    )
                )
            );

        _sportsContract
            .GetOrCreateAthleteProfileAsync(tenantId, childContactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AthleteProfileDto(
                        profileId,
                        childContactId,
                        tenantId,
                        true,
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );

        _sportsContract
            .AddSportParticipationAsync(
                tenantId,
                profileId,
                sportId,
                null,
                "Beginner",
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AthleteSportParticipationDto(
                        Guid.NewGuid(),
                        profileId,
                        sportId,
                        "Football",
                        "كرة القدم",
                        null,
                        null,
                        null,
                        "Beginner",
                        DateOnly.FromDateTime(DateTime.UtcNow),
                        true
                    )
                )
            );

        var command = new RegisterChildAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Leo",
            LastNameEn: "Messi",
            FirstNameAr: "ليو",
            LastNameAr: "ميسي",
            DateOfBirth: new DateOnly(2015, 6, 24),
            Gender: "Male",
            NationalId: "NAT-12345678",
            GuardianName: "Jorge Messi",
            GuardianPhone: "+966500000001",
            GuardianRelationship: "Father",
            EmergencyContactName: "Celia Messi",
            EmergencyContactPhone: "+966500000002",
            MedicalClearanceSigned: true,
            MedicalNotes: "Mild asthma",
            GuardianConsentSigned: true,
            InitialSportId: sportId,
            InitialDisciplineId: null,
            InitialSkillLevel: "Beginner"
        );

        // Act
        var result = await _registerChildHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.FirstNameEn.Should().Be("Leo");
        result.Value.IsMinor.Should().BeTrue();
        result.Value.Participations.Should().HaveCount(1);
        result.Value.ContactId.Should().Be(childContactId);
        result.Value.GuardianContactId.Should().Be(guardianContactId);
        await _contactContract
            .Received(1)
            .EnsureGuardianRelationshipAsync(
                tenantId,
                guardianContactId,
                childContactId,
                Arg.Any<CancellationToken>()
            );
        await _sportsContract
            .Received(1)
            .GetOrCreateAthleteProfileAsync(tenantId, childContactId, Arg.Any<CancellationToken>());
        await _athleteRepository
            .Received(1)
            .AddAsync(Arg.Any<AcademyAthlete>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterChildAthlete_WithoutGuardianConsent_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var command = new RegisterChildAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Leo",
            LastNameEn: "Messi",
            FirstNameAr: "ليو",
            LastNameAr: "ميسي",
            DateOfBirth: new DateOnly(2015, 6, 24),
            Gender: "Male",
            NationalId: null,
            GuardianName: "Jorge Messi",
            GuardianPhone: "+966500000001",
            GuardianRelationship: "Father",
            EmergencyContactName: null,
            EmergencyContactPhone: null,
            MedicalClearanceSigned: false,
            MedicalNotes: null,
            GuardianConsentSigned: false // Consent missing
        );

        // Act
        var result = await _registerChildHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Consent");
    }

    [Fact]
    public async Task RegisterAdultAthlete_SucceedsWithoutGuardianRequirements()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        var adultContactId = Guid.NewGuid();
        _contactContract
            .GetOrCreatePersonContactAsync(
                tenantId,
                "Cristiano Ronaldo",
                "Cristiano",
                "Ronaldo",
                new DateOnly(1995, 2, 5),
                false,
                null,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(adultContactId));

        _sportsContract
            .GetOrCreateAthleteProfileAsync(tenantId, adultContactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AthleteProfileDto(
                        profileId,
                        adultContactId,
                        tenantId,
                        true,
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );

        var command = new RegisterAdultAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Cristiano",
            LastNameEn: "Ronaldo",
            FirstNameAr: "كريستيانو",
            LastNameAr: "رونالدو",
            DateOfBirth: new DateOnly(1995, 2, 5),
            Gender: "Male",
            NationalId: "NAT-CR7",
            PhoneNumber: "+966500000003",
            EmergencyContactName: "Georgina",
            EmergencyContactPhone: "+966500000003",
            MedicalClearanceSigned: true,
            MedicalNotes: null
        );

        // Act
        var result = await _registerAdultHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsMinor.Should().BeFalse();
        result.Value.GuardianContactId.Should().BeNull();
    }

    [Fact]
    public async Task LinkSiblingAthlete_ReusesGuardianContactId()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var existingGuardianContactId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var siblingContactId = Guid.NewGuid();

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        _contactContract
            .GetOrCreatePersonContactAsync(
                tenantId,
                "Thiago Messi",
                "Thiago",
                "Messi",
                new DateOnly(2012, 11, 2),
                true,
                null,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(siblingContactId));

        _contactContract
            .EnsureGuardianRelationshipAsync(
                tenantId,
                existingGuardianContactId,
                siblingContactId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CanonicalGuardianLinkDto(
                        Guid.NewGuid(),
                        existingGuardianContactId,
                        siblingContactId,
                        "Guardian"
                    )
                )
            );

        _sportsContract
            .GetOrCreateAthleteProfileAsync(tenantId, siblingContactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AthleteProfileDto(
                        profileId,
                        siblingContactId,
                        tenantId,
                        true,
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );

        var command = new LinkSiblingAthleteCommand(
            GuardianContactId: existingGuardianContactId,
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Thiago",
            LastNameEn: "Messi",
            FirstNameAr: "تياغو",
            LastNameAr: "ميسي",
            DateOfBirth: new DateOnly(2012, 11, 2),
            Gender: "Male",
            NationalId: null,
            GuardianName: "Jorge Messi",
            GuardianPhone: "+966500000001",
            GuardianRelationship: "Father",
            EmergencyContactName: null,
            EmergencyContactPhone: null,
            MedicalClearanceSigned: true,
            MedicalNotes: null,
            GuardianConsentSigned: true
        );

        // Act
        var result = await _linkSiblingHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.GuardianContactId.Should().Be(existingGuardianContactId);
        result.Value.ContactId.Should().Be(siblingContactId);
        // Verify guardian contact was NOT created again - existing guardian contact was linked
        await _contactContract
            .Received(1)
            .EnsureGuardianRelationshipAsync(
                tenantId,
                existingGuardianContactId,
                siblingContactId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CoachWithoutSafeguarding_CannotSeeMinorNationalIdOrMedicalNotes()
    {
        // Arrange: Coach caller without safeguarding / compliance authority
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        // Coach has general attendance/session view, NOT safeguarding or compliance.dsr.view
        _currentUser.HasPermission("academy-sessions.view").Returns(true);
        _currentUser.HasPermission("academy-safeguarding.view").Returns(false);
        _currentUser.HasPermission("compliance_dsr.view").Returns(false);
        _currentUser.HasPermission("contact.people.manage-pii").Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            PrimaryBranchId = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            DateOfBirth = new DateOnly(2015, 6, 24),
            Gender = "Male",
            IsMinor = true,
            NationalId = "SECRET-NAT-ID-12345",
            GuardianName = "Jorge Messi",
            GuardianPhone = "+966500000001",
            MedicalNotes = "Severe peanut allergy",
            Status = "Active",
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _sportsContract
            .GetAthleteParticipationsAsync(
                athlete.AthleteProfileId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                    Array.Empty<AthleteSportParticipationDto>()
                )
            );

        // Act: unassigned coach without active session assignment
        var unassignedCoachHandler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );
        var result = await unassignedCoachHandler.Handle(
            new GetAthleteByIdQuery(athleteId),
            CancellationToken.None
        );

        // Assert: Sensitive minor PII is masked fail-closed
        result.IsSuccess.Should().BeTrue();
        result.Value.NationalId.Should().BeNull();
        result.Value.MedicalNotes.Should().BeNull();
    }

    [Fact]
    public async Task SafeguardingOfficer_CanSeeMinorMedicalNotes()
    {
        // Arrange: Safeguarding officer with academy-safeguarding.view
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-safeguarding.view").Returns(true);
        _currentUser.HasPermission("compliance_dsr.view").Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            PrimaryBranchId = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            DateOfBirth = new DateOnly(2015, 6, 24),
            Gender = "Male",
            IsMinor = true,
            NationalId = "SECRET-NAT-ID-12345",
            GuardianName = "Jorge Messi",
            GuardianPhone = "+966500000001",
            MedicalNotes = "Severe peanut allergy",
            Status = "Active",
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _sportsContract
            .GetAthleteParticipationsAsync(
                athlete.AthleteProfileId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                    Array.Empty<AthleteSportParticipationDto>()
                )
            );

        // Act: unassigned coach without active session assignment
        var unassignedCoachHandler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );
        var result = await unassignedCoachHandler.Handle(
            new GetAthleteByIdQuery(athleteId),
            CancellationToken.None
        );

        // Assert: Safeguarding officer sees medical notes, but NationalId is still restricted
        result.IsSuccess.Should().BeTrue();
        result.Value.MedicalNotes.Should().Be("Severe peanut allergy");
        result.Value.NationalId.Should().BeNull();
    }

    [Fact]
    public async Task ComplianceOfficer_CanSeeMinorNationalId()
    {
        // Arrange: Compliance officer with compliance_dsr.view
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("compliance_dsr.view").Returns(true);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            PrimaryBranchId = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            FirstNameAr = "ليو",
            LastNameAr = "ميسي",
            DateOfBirth = new DateOnly(2015, 6, 24),
            Gender = "Male",
            IsMinor = true,
            NationalId = "SECRET-NAT-ID-12345",
            GuardianName = "Jorge Messi",
            GuardianPhone = "+966500000001",
            MedicalNotes = "Severe peanut allergy",
            Status = "Active",
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);
        _sportsContract
            .GetAthleteParticipationsAsync(
                athlete.AthleteProfileId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                    Array.Empty<AthleteSportParticipationDto>()
                )
            );

        var handler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );
        var result = await handler.Handle(
            new GetAthleteByIdQuery(athleteId),
            CancellationToken.None
        );

        // Assert: Compliance officer sees NationalId and medical notes
        result.IsSuccess.Should().BeTrue();
        result.Value.NationalId.Should().Be("SECRET-NAT-ID-12345");
        result.Value.MedicalNotes.Should().Be("Severe peanut allergy");
    }

    [Fact]
    public async Task CrossTenantAccess_FailsClosedWithNotFound()
    {
        // Arrange: Caller has tenant A, athlete belongs to tenant B
        var callerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        _currentUser.TenantId.Returns(callerTenantId);
        _currentUser.CanAccessTenant(callerTenantId).Returns(true);
        _currentUser.CanAccessTenant(otherTenantId).Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = otherTenantId, // Different tenant
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Foreign",
            LastNameEn = "Athlete",
            FirstNameAr = "أجنبي",
            LastNameAr = "رياضي",
            DateOfBirth = new DateOnly(2010, 1, 1),
            Gender = "Male",
            IsMinor = false,
            Status = "Active",
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        // Act: unassigned coach without active session assignment
        var unassignedCoachHandler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );
        var result = await unassignedCoachHandler.Handle(
            new GetAthleteByIdQuery(athleteId),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.NotFound");
    }

    [Fact]
    public async Task GetAthleteById_WhenBranchAccessUnauthorized_FailsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(false);
        _currentUser.HasPermission("academy-programs.manage").Returns(false);

        var athlete = new AcademyAthlete
        {
            Id = athleteId,
            TenantId = tenantId,
            PrimaryBranchId = branchId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Leo",
            LastNameEn = "Messi",
            Status = "Active",
        };

        _athleteRepository.GetByIdAsync(athleteId, Arg.Any<CancellationToken>()).Returns(athlete);

        var deniedScopeHandler = new GetAthleteByIdQueryHandler(
            _athleteRepository,
            _sportsContract,
            _currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.SingleBranchScope(Guid.NewGuid()),
            Substitute.For<IAcademyAssignmentScopeGuard>()
        );

        var result = await deniedScopeHandler.Handle(
            new GetAthleteByIdQuery(athleteId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Error.NotFound");
    }

    [Fact]
    public async Task RegisterChildAthlete_WhenAgeIs18OrOver_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25));

        var command = new RegisterChildAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Adult",
            LastNameEn: "Person",
            FirstNameAr: "شخص",
            LastNameAr: "بالغ",
            DateOfBirth: dob,
            Gender: "Male",
            NationalId: "NAT-99999999",
            GuardianName: "Guardian Name",
            GuardianPhone: "+966500000001",
            GuardianRelationship: "Father",
            EmergencyContactName: "Emergency Name",
            EmergencyContactPhone: "+966500000002",
            MedicalClearanceSigned: true,
            MedicalNotes: null,
            GuardianConsentSigned: true,
            InitialSportId: Guid.NewGuid(),
            InitialDisciplineId: null,
            InitialSkillLevel: "Beginner"
        );

        // Act
        var result = await _registerChildHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("DateOfBirth");
        result.Error.Message.Should().Contain("under 18 years");
    }

    [Fact]
    public async Task RegisterAdultAthlete_WhenAgeIsUnder18_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);

        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-12));

        var command = new RegisterAdultAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Child",
            LastNameEn: "Person",
            FirstNameAr: "طفل",
            LastNameAr: "صغير",
            DateOfBirth: dob,
            Gender: "Male",
            NationalId: "NAT-88888888",
            PhoneNumber: "+966500000001",
            EmergencyContactName: "Emergency Name",
            EmergencyContactPhone: "+966500000002",
            MedicalClearanceSigned: true,
            MedicalNotes: null,
            InitialSportId: Guid.NewGuid(),
            InitialDisciplineId: null,
            InitialSkillLevel: "Beginner"
        );

        // Act
        var result = await _registerAdultHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("DateOfBirth");
        result.Error.Message.Should().Contain("at least 18 years");
    }

    [Fact]
    public async Task RegisterAdultAthlete_NormalizesEgyptianMobileAndRejectsInvalidPrefix()
    {
        var tenantId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        tenantInfoResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(tenantId, "Ahly SC", "AHLY", CountryCode: "EG"));
        var handler = new RegisterAdultAthleteCommandHandler(
            _athleteRepository,
            _unitOfWork,
            _sportsContract,
            _contactContract,
            _numberGenerator,
            _currentUser,
            AcademyTestDoubles.EnabledFeatures(),
            AcademyTestDoubles.AllowAllBranches(),
            tenantInfoResolver
        );

        _currentUser.TenantId.Returns(tenantId);
        _currentUser.CanAccessTenant(tenantId).Returns(true);
        _currentUser.HasPermission("academy-overview.view").Returns(true);
        _currentUser.HasPermission("academy-programs.manage").Returns(true);
        _numberGenerator
            .NextAthleteNumberAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("ATH-00099");
        _contactContract
            .GetOrCreatePersonContactAsync(
                tenantId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<DateOnly>(),
                false,
                "+201012345678",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(contactId));
        _sportsContract
            .GetOrCreateAthleteProfileAsync(tenantId, contactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AthleteProfileDto(
                        profileId,
                        contactId,
                        tenantId,
                        true,
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );

        var validCmd = new RegisterAdultAthleteCommand(
            PrimaryBranchId: Guid.NewGuid(),
            FirstNameEn: "Yassin",
            LastNameEn: "Mostafa",
            FirstNameAr: "ياسين",
            LastNameAr: "مصطفى",
            DateOfBirth: new DateOnly(1998, 4, 15),
            Gender: "Male",
            NationalId: "29804150101234",
            PhoneNumber: "01012345678",
            EmergencyContactName: null,
            EmergencyContactPhone: null,
            MedicalClearanceSigned: true,
            MedicalNotes: null
        );

        var ok = await handler.Handle(validCmd, CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        ok.Value.PhoneNumber.Should().Be("+201012345678");

        var invalidPhone = await handler.Handle(
            validCmd with
            {
                PhoneNumber = "01312345678",
            },
            CancellationToken.None
        );
        invalidPhone.IsFailure.Should().BeTrue();
        invalidPhone.Error.Code.Should().Be("PhoneNumber");

        var invalidNationalId = await handler.Handle(
            validCmd with
            {
                NationalId = "29002300101234",
            },
            CancellationToken.None
        );
        invalidNationalId.IsFailure.Should().BeTrue();
        invalidNationalId.Error.Code.Should().Be("NationalId");
    }
}
