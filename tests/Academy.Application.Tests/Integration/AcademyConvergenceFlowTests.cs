using System.Text;
using System.Text.Json.Nodes;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Policies;
using Academy.Application.Queries;
using Academy.Application.Search;
using Academy.Application.Security;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using Academy.Infrastructure.DataExchange;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Reporting;
using Academy.Infrastructure.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Application.Search;
using Core.Application.Security;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using TestCommon.Authorization;

namespace Academy.Application.Tests.Integration;

public sealed class AcademyConvergenceFlowTests : IDisposable
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _actorUserId = Guid.NewGuid();
    private readonly string _dbName = $"academy-conv-flow-{Guid.NewGuid():N}";
    private readonly PostgreSqlAcademyDbContext _db;

    public AcademyConvergenceFlowTests()
    {
        _db = OpenContext(
            FakeCurrentUser
                .Authenticated()
                .ForTenant(_tenantId)
                .WithId(_actorUserId)
                .WithPermissions(
                    "academy-overview.view",
                    "academy-programs.view",
                    "academy-programs.create",
                    "academy-programs.update",
                    "academy-offerings.view",
                    "academy-offerings.create",
                    "academy-locations.view",
                    "academy-locations.create",
                    "academy-athletes.view",
                    "academy-athletes.create",
                    "academy-athletes.update",
                    "academy-trials.view",
                    "academy-trials.create",
                    "academy-trials.review",
                    "academy-trials.update",
                    "academy-enrollments.view",
                    "academy-enrollments.create",
                    "academy-enrollments.update",
                    "academy-enrollments.override",
                    "academy-enrollments.commercial-override",
                    "academy-groups.view",
                    "academy-groups.create",
                    "academy-groups.update",
                    "academy-sessions.view",
                    "academy-sessions.view-all",
                    "academy-sessions.create",
                    "academy-sessions.update",
                    "academy-attendance.view",
                    "academy-attendance.record",
                    "academy-attendance.override",
                    "academy-safeguarding.view",
                    "branches.scope-override"
                )
        );
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public async Task Intake_DuplicateScorer_Quota_QrReadOnly_Rotate_And_PublicNonPiiCard_WorkEndToEnd()
    {
        var user = BuildFullAcademyUser();
        await using var ctx = OpenContext(user);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(ctx);
        var unitOfWork = new AcademyUnitOfWork(ctx);

        var sportsContract = BuildSportsCatalogContract();
        var contactContract = BuildContactContract();
        var numberCounter = 0;
        var numberGen = Substitute.For<IAthleteNumberGenerator>();
        numberGen
            .NextAthleteNumberAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult($"ATH-{++numberCounter:00000}"));

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(_tenantId, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(_tenantId, "Academy.MaxAthletes", Arg.Any<CancellationToken>())
            .Returns(2);

        var tenantInfoResolver = BuildTenantInfoResolver(isActive: true, isSuspended: false);
        var scopeGuard = AcademyTestDoubles.UnrestrictedScopeGuard();
        var safeguardingEvaluator = new AcademyYouthSafeguardingFieldEvaluator(user, scopeGuard);
        var localizer = Substitute.For<ILocalizer>();

        var registerChildHandler = new RegisterChildAthleteCommandHandler(
            athleteRepo,
            unitOfWork,
            sportsContract,
            contactContract,
            numberGen,
            user,
            localizer,
            featureChecker,
            AcademyTestDoubles.AllowAllBranches(),
            tenantInfoResolver,
            safeguardingEvaluator
        );

        var childDob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-11));
        var firstChildResult = await registerChildHandler.Handle(
            new RegisterChildAthleteCommand(
                PrimaryBranchId: _branchId,
                FirstNameEn: "Youssef",
                LastNameEn: "Nabil",
                FirstNameAr: "يوسف",
                LastNameAr: "نبيل",
                DateOfBirth: childDob,
                Gender: "Male",
                NationalId: "29901011234567",
                GuardianName: "Nabil Hassan",
                GuardianPhone: "+966501234567",
                GuardianRelationship: "Father",
                EmergencyContactName: "Mona Hassan",
                EmergencyContactPhone: "+966509876543",
                MedicalClearanceSigned: true,
                MedicalNotes: "Mild asthma",
                GuardianConsentSigned: true,
                InitialSportId: TrialRubricPolicy.FootballSportId
            ),
            CancellationToken.None
        );

        firstChildResult.IsSuccess.Should().BeTrue();
        var athleteDto = firstChildResult.Value;
        athleteDto.IsMinor.Should().BeTrue();
        athleteDto.PhoneNumber.Should().BeNull();
        athleteDto.MembershipNumber.Should().Be("ATH-00001");
        typeof(AthleteDto).GetProperty("QrCodeToken").Should().BeNull();

        // Duplicate scorer screening (Step 1 intake) with guardian-phone authority vs restricted blind-oracle caller
        var idEncryption = AcademyTestDoubles.PassthroughIdEncryption();
        var duplicateServiceAuthorized = new AcademyIntakeDuplicateService(
            athleteRepo,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            idEncryption
        );

        var matchesResult = await duplicateServiceAuthorized.FindCandidatesAsync(
            new AcademyDuplicateCheckRequest(
                FullName: "Youssef Nabil",
                Email: null,
                Phone: "0501234567",
                PhoneRegionCode: "SA"
            ),
            CancellationToken.None
        );
        matchesResult.IsSuccess.Should().BeTrue();
        var topMatch = Assert.Single(matchesResult.Value);
        topMatch.EncryptedAthleteId.Should().Be($"enc-{athleteDto.Id:N}");
        topMatch.MembershipNumber.Should().Be("ATH-00001");
        topMatch.Score.Should().BeGreaterThan(0);

        var restrictedUser = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(Guid.NewGuid())
            .WithPermissions("academy-athletes.view");
        var duplicateServiceNoPhoneAuth = new AcademyIntakeDuplicateService(
            athleteRepo,
            restrictedUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            idEncryption
        );
        var phoneOnlyQueryResult = await duplicateServiceNoPhoneAuth.FindCandidatesAsync(
            new AcademyDuplicateCheckRequest(
                FullName: null,
                Email: null,
                Phone: "+966501234567",
                PhoneRegionCode: "SA"
            ),
            CancellationToken.None
        );
        phoneOnlyQueryResult.IsSuccess.Should().BeTrue();
        phoneOnlyQueryResult.Value.Should().BeEmpty();

        // Duplicate candidate rejection on RegisterChildAthleteCommand
        var duplicateCreateResult = await registerChildHandler.Handle(
            new RegisterChildAthleteCommand(
                PrimaryBranchId: _branchId,
                FirstNameEn: "Youssef",
                LastNameEn: "Nabil",
                FirstNameAr: "يوسف",
                LastNameAr: "نبيل",
                DateOfBirth: childDob,
                Gender: "Male",
                NationalId: null,
                GuardianName: "Nabil Hassan",
                GuardianPhone: "+966501234567",
                GuardianRelationship: "Father",
                EmergencyContactName: null,
                EmergencyContactPhone: null,
                MedicalClearanceSigned: true,
                MedicalNotes: null,
                GuardianConsentSigned: true
            ),
            CancellationToken.None
        );
        duplicateCreateResult.IsFailure.Should().BeTrue();
        duplicateCreateResult.Error.Code.Should().Be("Athlete.DuplicateCandidate");

        // Second distinct child athlete succeeds (2 of 2 quota), third hits MaxAthletes quota
        var secondChildResult = await registerChildHandler.Handle(
            new RegisterChildAthleteCommand(
                PrimaryBranchId: _branchId,
                FirstNameEn: "Karim",
                LastNameEn: "Tarek",
                FirstNameAr: "كريم",
                LastNameAr: "طارق",
                DateOfBirth: childDob.AddYears(-1),
                Gender: "Male",
                NationalId: null,
                GuardianName: "Tarek Adel",
                GuardianPhone: "+966502223334",
                GuardianRelationship: "Father",
                EmergencyContactName: null,
                EmergencyContactPhone: null,
                MedicalClearanceSigned: true,
                MedicalNotes: null,
                GuardianConsentSigned: true
            ),
            CancellationToken.None
        );
        secondChildResult.IsSuccess.Should().BeTrue();

        var quotaBlockedResult = await registerChildHandler.Handle(
            new RegisterChildAthleteCommand(
                PrimaryBranchId: _branchId,
                FirstNameEn: "Ziad",
                LastNameEn: "Samir",
                FirstNameAr: "زياد",
                LastNameAr: "سمير",
                DateOfBirth: childDob.AddYears(-2),
                Gender: "Male",
                NationalId: null,
                GuardianName: "Samir Fathy",
                GuardianPhone: "+966503334445",
                GuardianRelationship: "Father",
                EmergencyContactName: null,
                EmergencyContactPhone: null,
                MedicalClearanceSigned: true,
                MedicalNotes: null,
                GuardianConsentSigned: true
            ),
            CancellationToken.None
        );
        quotaBlockedResult.IsFailure.Should().BeTrue();
        quotaBlockedResult.Error.Code.Should().Be("Academy.MaxAthletesQuotaExceeded");

        // QR GET is strictly read-only (zero DB mutations) and generates PNG data URI via Core QrCodeGenerator
        var qrGenerator = new QrCodeGenerator();
        var getQrHandler = new GetAthleteQrQueryHandler(
            athleteRepo,
            qrGenerator,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            scopeGuard
        );
        var initialQrResult = await getQrHandler.Handle(
            new GetAthleteQrQuery(athleteDto.Id),
            CancellationToken.None
        );
        initialQrResult.IsSuccess.Should().BeTrue();
        ctx.ChangeTracker.HasChanges().Should().BeFalse();
        var initialToken = initialQrResult.Value.CardToken;
        initialToken.Should().NotBeNullOrWhiteSpace();
        initialQrResult.Value.QrCodeDataUri.Should().StartWith("data:image/png;base64,");

        // QR rotate mints new CSPRNG token, logs security audit, and invalidates old token immediately
        var auditService = Substitute.For<IAuditService>();
        var rotateQrHandler = new RotateAthleteQrCommandHandler(
            athleteRepo,
            unitOfWork,
            qrGenerator,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            auditService,
            idEncryption
        );
        var rotateResult = await rotateQrHandler.Handle(
            new RotateAthleteQrCommand(athleteDto.Id),
            CancellationToken.None
        );
        rotateResult.IsSuccess.Should().BeTrue();
        var rotatedToken = rotateResult.Value.CardToken;
        rotatedToken.Should().NotBe(initialToken);
        rotateResult
            .Value.CardUrl.Should()
            .Be($"/academy/card/{Uri.EscapeDataString(rotatedToken)}");
        await auditService
            .Received(1)
            .LogSecurityEventAsync(
                "ACADEMY_ATHLETE_QR_ROTATED",
                Arg.Is<string>(s =>
                    s.Contains($"enc-{athleteDto.Id:N}") && !s.Contains(athleteDto.Id.ToString())
                ),
                Arg.Any<CancellationToken>()
            );

        var branchReader = BuildBranchReader();
        var cardHandler = new GetAthleteCardQueryHandler(
            athleteRepo,
            sportsContract,
            featureChecker,
            tenantInfoResolver,
            branchReader
        );

        var oldCardResult = await cardHandler.Handle(
            new GetAthleteCardQuery(initialToken),
            CancellationToken.None
        );
        oldCardResult.IsFailure.Should().BeTrue();

        var activeCardResult = await cardHandler.Handle(
            new GetAthleteCardQuery(rotatedToken),
            CancellationToken.None
        );
        activeCardResult.IsSuccess.Should().BeTrue();
        var card = activeCardResult.Value;
        card.MembershipNumber.Should().Be("ATH-00001");
        card.AcademyNameEn.Should().Be("Hilal Sports Club");
        card.AcademyNameAr.Should().Be("Hilal Sports Club");
        card.PrimaryBranchNameEn.Should().Be("Riyadh Main Branch");
        card.Sports.Should()
            .ContainSingle(s => s.SportNameEn == "Football" && s.SportNameAr == "كرة القدم");
        typeof(AthleteCardDto).GetProperty("AthleteId").Should().BeNull();

        // Disabled feature fails closed 404 on public card
        featureChecker
            .IsEnabledAsync(_tenantId, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var disabledCardResult = await cardHandler.Handle(
            new GetAthleteCardQuery(rotatedToken),
            CancellationToken.None
        );
        disabledCardResult.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task TrialRubric_DynamicPerSport_And_TwoKeyTrialEvaluation_AlignWithSportsCore()
    {
        var user = BuildFullAcademyUser();
        await using var ctx = OpenContext(user);
        var seasonRepo = new AcademyRepository<AcademySeason>(ctx);
        var programRepo = new AcademyRepository<AcademyProgram>(ctx);
        var offeringRepo = new AcademyRepository<ProgramOffering>(ctx);
        var locationRepo = new AcademyRepository<ExternalLocation>(ctx);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(ctx);
        var trialRepo = new AcademyRepository<AcademyTrial>(ctx);
        var unitOfWork = new AcademyUnitOfWork(ctx);

        var sportsContract = BuildSportsCatalogContract();
        var idEncryption = AcademyTestDoubles.PassthroughIdEncryption();
        var featureChecker = AcademyTestDoubles.EnabledFeatures();
        var localizer = Substitute.For<ILocalizer>();

        var rubricHandler = new GetActiveTrialRubricQueryHandler(
            user,
            sportsContract,
            idEncryption
        );
        var footballRubricRes = await rubricHandler.Handle(
            new GetActiveTrialRubricQuery(SportId: TrialRubricPolicy.FootballSportId),
            CancellationToken.None
        );
        var swimmingRubricRes = await rubricHandler.Handle(
            new GetActiveTrialRubricQuery(SportId: TrialRubricPolicy.SwimmingSportId),
            CancellationToken.None
        );

        footballRubricRes.IsSuccess.Should().BeTrue();
        swimmingRubricRes.IsSuccess.Should().BeTrue();
        footballRubricRes.Value.SportCode.Should().Be("FOOTBALL");
        swimmingRubricRes.Value.SportCode.Should().Be("SWIMMING");
        footballRubricRes.Value.SportId.Should().Be($"enc-{TrialRubricPolicy.FootballSportId:N}");
        footballRubricRes.Value.Criteria.Sum(c => c.WeightPercent).Should().Be(100m);
        swimmingRubricRes.Value.Criteria.Sum(c => c.WeightPercent).Should().Be(100m);
        footballRubricRes
            .Value.Criteria.Select(c => c.Key)
            .Should()
            .NotBeEquivalentTo(swimmingRubricRes.Value.Criteria.Select(c => c.Key));

        // Seed Season, Programs (Football + Swimming), Offerings, and Athlete
        var seasonRes = await new CreateSeasonCommandHandler(
            seasonRepo,
            unitOfWork,
            user,
            localizer
        ).Handle(
            new CreateSeasonCommand(
                "2026 Season",
                "موسم 2026",
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31)
            ),
            CancellationToken.None
        );
        seasonRes.IsSuccess.Should().BeTrue();

        var createProgHandler = new CreateProgramCommandHandler(
            programRepo,
            unitOfWork,
            sportsContract,
            user,
            localizer,
            featureChecker
        );
        var publishProgHandler = new PublishProgramCommandHandler(
            programRepo,
            unitOfWork,
            user,
            featureChecker
        );

        var swimProgRes = await createProgHandler.Handle(
            new CreateProgramCommand(
                TrialRubricPolicy.SwimmingSportId,
                null,
                "SWIM-U12",
                "Swimming U12",
                "سباحة تحت 12",
                null,
                null,
                8,
                12,
                ProgramLevel.Intermediate,
                GenderCriteria.Mixed
            ),
            CancellationToken.None
        );
        swimProgRes.IsSuccess.Should().BeTrue();
        (
            await publishProgHandler.Handle(
                new PublishProgramCommand(swimProgRes.Value.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var offeringRes = await new CreateProgramOfferingCommandHandler(
            offeringRepo,
            programRepo,
            seasonRepo,
            locationRepo,
            unitOfWork,
            user,
            localizer,
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new CreateProgramOfferingCommand(
                swimProgRes.Value.Id,
                _branchId,
                seasonRes.Value.Id,
                null,
                "Swimming U12 Riyadh",
                "سباحة تحت 12 الرياض",
                new DateOnly(2026, 2, 1),
                new DateOnly(2026, 11, 30),
                20,
                2
            ),
            CancellationToken.None
        );
        offeringRes.IsSuccess.Should().BeTrue();

        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = _branchId,
            MembershipNumber = "ATH-00100",
            QrCodeToken = "tok-swim-trial-1",
            FirstNameEn = "Omar",
            LastNameEn = "Saleh",
            FirstNameAr = "عمر",
            LastNameAr = "صالح",
            DateOfBirth = new DateOnly(2016, 4, 10),
            Gender = "Male",
            IsMinor = true,
            Status = "Active",
        };
        await athleteRepo.AddAsync(athlete, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        var trialRes = await new RequestTrialCommandHandler(
            trialRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            user,
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new RequestTrialCommand(
                athlete.Id,
                offeringRes.Value.Id,
                new DateOnly(2026, 3, 1),
                "16:30"
            ),
            CancellationToken.None
        );
        trialRes.IsSuccess.Should().BeTrue();

        var rubricScores = swimmingRubricRes
            .Value.Criteria.Select(
                (c, idx) =>
                    new RubricCriterionScoreDto(
                        c.Key,
                        c.LabelEn,
                        c.LabelAr,
                        c.WeightPercent,
                        idx == 0 ? 9.0m : 8.0m
                    )
            )
            .ToList();

        var evalRes = await new SubmitTrialEvaluationCommandHandler(
            trialRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            user,
            programRepo,
            sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        ).Handle(
            new SubmitTrialEvaluationCommand(
                trialRes.Value.Id,
                "Recommended for U12 competitive lane",
                ProgramLevel.Intermediate,
                null,
                "Strong stroke form",
                rubricScores
            ),
            CancellationToken.None
        );

        evalRes.IsSuccess.Should().BeTrue();
        evalRes.Value.SportId.Should().Be(TrialRubricPolicy.SwimmingSportId);
        evalRes.Value.SportCode.Should().Be("SWIMMING");
        evalRes.Value.OverallScore.Should().Be(8.30m);
        evalRes.Value.RubricBreakdownJson.Should().NotBeNullOrWhiteSpace();
        var breakdown = JsonNode.Parse(evalRes.Value.RubricBreakdownJson!)!;
        breakdown["schemaVersion"]!.GetValue<int>().Should().Be(1);
        breakdown["sportId"]!
            .GetValue<string>()
            .Should()
            .Be(TrialRubricPolicy.SwimmingSportId.ToString());

        var decideRes = await new DecideTrialCommandHandler(
            trialRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            user,
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new DecideTrialCommand(
                evalRes.Value.Id,
                Approved: true,
                Waitlisted: false,
                "Accepted into U12"
            ),
            CancellationToken.None
        );
        decideRes.IsSuccess.Should().BeTrue();
        decideRes.Value.Status.Should().Be("Accepted");
    }

    [Fact]
    public async Task Enrollment_AgeOverride_OverAgeHardBlock_And_CommercialWaiver_EnforceGovernanceLaws()
    {
        var userWithAll = BuildFullAcademyUser();
        await using var ctx = OpenContext(userWithAll);
        var seasonRepo = new AcademyRepository<AcademySeason>(ctx);
        var programRepo = new AcademyRepository<AcademyProgram>(ctx);
        var offeringRepo = new AcademyRepository<ProgramOffering>(ctx);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(ctx);
        var trialRepo = new AcademyRepository<AcademyTrial>(ctx);
        var enrollmentRepo = new AcademyRepository<AcademyEnrollment>(ctx);
        var unitOfWork = new AcademyUnitOfWork(ctx);

        var season = new AcademySeason
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            NameEn = "2026 Season",
            NameAr = "موسم 2026",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = SeasonStatus.Active,
        };
        var program = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SportId = TrialRubricPolicy.FootballSportId,
            Code = "FB-U12",
            NameEn = "Football U12",
            NameAr = "كرة قدم تحت 12",
            MinAge = 10,
            MaxAge = 12,
            Level = ProgramLevel.Intermediate,
            GenderCriteria = GenderCriteria.Mixed,
            Status = ProgramStatus.Published,
        };
        var offering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = program.Id,
            BranchId = _branchId,
            SeasonId = season.Id,
            NameEn = "Football U12 Term",
            NameAr = "كرة قدم تحت 12 فصل",
            StartDate = new DateOnly(2026, 1, 15),
            EndDate = new DateOnly(2026, 11, 30),
            MaxCapacity = 25,
            MinCapacity = 5,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var overAgeAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = _branchId,
            MembershipNumber = "ATH-00201",
            QrCodeToken = "tok-over-age",
            FirstNameEn = "Faris",
            LastNameEn = "Majed",
            FirstNameAr = "فارس",
            LastNameAr = "ماجد",
            DateOfBirth = new DateOnly(2012, 6, 1), // CompetitionAge in 2026 = 14 (> 12)
            Gender = "Male",
            IsMinor = true,
            Status = "Active",
        };

        var underAgeAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = _branchId,
            MembershipNumber = "ATH-00202",
            QrCodeToken = "tok-under-age",
            FirstNameEn = "Rami",
            LastNameEn = "Walid",
            FirstNameAr = "رامي",
            LastNameAr = "وليد",
            DateOfBirth = new DateOnly(2018, 6, 1), // CompetitionAge in 2026 = 8 (< 10)
            Gender = "Male",
            IsMinor = true,
            Status = "Active",
        };

        await seasonRepo.AddAsync(season, CancellationToken.None);
        await programRepo.AddAsync(program, CancellationToken.None);
        await offeringRepo.AddAsync(offering, CancellationToken.None);
        await athleteRepo.AddAsync(overAgeAthlete, CancellationToken.None);
        await athleteRepo.AddAsync(underAgeAthlete, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        var pricingContract = BuildPricingContract(1200m, "SAR");
        var financeContract = BuildFinanceContract();
        var sportsContract = BuildSportsCatalogContract();
        var auditService = Substitute.For<IAuditService>();

        // 1. Over-age is ALWAYS hard-blocked even when caller has academy-enrollments.override
        var enrollHandlerWithOverride = new CreateGovernedEnrollmentCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            trialRepo,
            pricingContract,
            unitOfWork,
            userWithAll,
            programRepo,
            seasonRepo,
            auditService,
            AcademyTestDoubles.AllowAllBranches()
        );
        var overAgeRes = await enrollHandlerWithOverride.Handle(
            new CreateGovernedEnrollmentCommand(
                overAgeAthlete.Id,
                offering.Id,
                AgeOverrideJustification: "Director attempt"
            ),
            CancellationToken.None
        );
        overAgeRes.IsFailure.Should().BeTrue();
        overAgeRes.Error.Code.Should().Be("AgeIneligibleOverAge");

        // 2. Under-age without academy-enrollments.override -> Forbidden
        var userWithoutOverride = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_actorUserId)
            .WithPermissions("academy-enrollments.create", "branches.scope-override");
        var enrollHandlerNoOverride = new CreateGovernedEnrollmentCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            trialRepo,
            pricingContract,
            unitOfWork,
            userWithoutOverride,
            programRepo,
            seasonRepo,
            auditService,
            AcademyTestDoubles.AllowAllBranches()
        );
        var underAgeForbidden = await enrollHandlerNoOverride.Handle(
            new CreateGovernedEnrollmentCommand(
                underAgeAthlete.Id,
                offering.Id,
                AgeOverrideJustification: "Exceptional talent"
            ),
            CancellationToken.None
        );
        underAgeForbidden.IsFailure.Should().BeTrue();
        underAgeForbidden.Error.Code.Should().Be("AgeIneligibleUnderAge");
        underAgeForbidden.Error.Type.Should().Be(ErrorType.Forbidden);

        // 3. Under-age with permission but blank justification -> Validation
        var underAgeNoReason = await enrollHandlerWithOverride.Handle(
            new CreateGovernedEnrollmentCommand(
                underAgeAthlete.Id,
                offering.Id,
                AgeOverrideJustification: "  "
            ),
            CancellationToken.None
        );
        underAgeNoReason.IsFailure.Should().BeTrue();
        underAgeNoReason.Error.Code.Should().Be("AgeIneligibleUnderAge");
        underAgeNoReason.Error.Type.Should().Be(ErrorType.Validation);

        // 4. Under-age with permission + justification -> succeeds with IsAgeOverride = true + Audit log
        var underAgeApproved = await enrollHandlerWithOverride.Handle(
            new CreateGovernedEnrollmentCommand(
                underAgeAthlete.Id,
                offering.Id,
                AgeOverrideJustification: "Head Coach playing-up endorsement"
            ),
            CancellationToken.None
        );
        underAgeApproved.IsSuccess.Should().BeTrue();
        underAgeApproved.Value.IsAgeOverride.Should().BeTrue();
        await auditService
            .Received(1)
            .LogEntityChangeAsync(
                "AgeOverride",
                "AcademyEnrollment",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Is<string>(s =>
                    s.Contains("UnderAgeEnrollmentOverride")
                    && s.Contains("Head Coach playing-up endorsement")
                ),
                "AgeEligibilityOverride",
                Arg.Any<CancellationToken>()
            );

        // 5. Handoff to Finance (Invoiced) + Commercial Waiver enforcement on Activate
        var handoffRes = await new HandoffEnrollmentToFinanceCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            financeContract,
            unitOfWork,
            userWithAll,
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new HandoffEnrollmentToFinanceCommand(underAgeApproved.Value.Id),
            CancellationToken.None
        );
        handoffRes.IsSuccess.Should().BeTrue();
        handoffRes.Value.BillingStatus.Should().Be("Invoiced");

        // Missing commercial waiver reason -> Validation
        var activateHandlerFull = new ActivateEnrollmentCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            userWithAll,
            programRepo,
            sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            auditService
        );
        var missingWaiverRes = await activateHandlerFull.Handle(
            new ActivateEnrollmentCommand(underAgeApproved.Value.Id),
            CancellationToken.None
        );
        missingWaiverRes.IsFailure.Should().BeTrue();
        missingWaiverRes.Error.Code.Should().Be("CommercialExceptionRequired");

        // Missing commercial-override permission -> Forbidden
        var userNoCommercialPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_actorUserId)
            .WithPermissions("academy-enrollments.update", "branches.scope-override");
        var activateHandlerDenied = new ActivateEnrollmentCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            userNoCommercialPerm,
            programRepo,
            sportsContract,
            AcademyTestDoubles.AllowAllBranches(),
            auditService
        );
        var deniedWaiverRes = await activateHandlerDenied.Handle(
            new ActivateEnrollmentCommand(
                underAgeApproved.Value.Id,
                null,
                "Scholarship",
                "Board approved"
            ),
            CancellationToken.None
        );
        deniedWaiverRes.IsFailure.Should().BeTrue();
        deniedWaiverRes.Error.Code.Should().Be("CommercialOverrideDenied");

        // Authorized commercial waiver -> Active + SportParticipation synced + Audit logged
        var activeRes = await activateHandlerFull.Handle(
            new ActivateEnrollmentCommand(
                underAgeApproved.Value.Id,
                "Term A",
                "Scholarship",
                "Full club waiver #44"
            ),
            CancellationToken.None
        );
        activeRes.IsSuccess.Should().BeTrue();
        activeRes.Value.Status.Should().Be("Active");
        await sportsContract
            .Received(1)
            .AddSportParticipationAsync(
                _tenantId,
                underAgeAthlete.AthleteProfileId,
                program.SportId,
                program.DisciplineId,
                "Beginner",
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Groups_Sessions_BulkAttendance_Correction_And_Notifications_PreserveDomainAndSecurityContracts()
    {
        var user = BuildFullAcademyUser();
        await using var ctx = OpenContext(user);
        var programRepo = new AcademyRepository<AcademyProgram>(ctx);
        var seasonRepo = new AcademyRepository<AcademySeason>(ctx);
        var offeringRepo = new AcademyRepository<ProgramOffering>(ctx);
        var locationRepo = new AcademyRepository<ExternalLocation>(ctx);
        var groupRepo = new AcademyRepository<TrainingGroup>(ctx);
        var coachRepo = new AcademyRepository<TrainingGroupCoach>(ctx);
        var membershipRepo = new AcademyRepository<GroupMembership>(ctx);
        var enrollmentRepo = new AcademyRepository<AcademyEnrollment>(ctx);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(ctx);
        var unitOfWork = new AcademyUnitOfWork(ctx);

        var coachStaffId = Guid.NewGuid();
        var coachUserId = Guid.NewGuid();
        var opsUserId = Guid.NewGuid();

        var season = new AcademySeason
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            NameEn = "2026 Fall",
            NameAr = "خريف 2026",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = SeasonStatus.Active,
        };
        var program = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SportId = TrialRubricPolicy.FootballSportId,
            Code = "FB-ACAD",
            NameEn = "Football Squad",
            NameAr = "فريق كرة القدم",
            MinAge = 8,
            MaxAge = 16,
            Level = ProgramLevel.Intermediate,
            GenderCriteria = GenderCriteria.Mixed,
            Status = ProgramStatus.Published,
        };
        var offering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = program.Id,
            BranchId = _branchId,
            SeasonId = season.Id,
            NameEn = "Football Squad Term 1",
            NameAr = "فريق كرة القدم الفصل ١",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MaxCapacity = 20,
            MinCapacity = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };
        var location = new ExternalLocation
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchId,
            NameEn = "North Pitch",
            NameAr = "الملعب الشمالي",
            IsActive = true,
        };
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = _branchId,
            MembershipNumber = "ATH-00301",
            QrCodeToken = "tok-session-1",
            FirstNameEn = "Bilal",
            LastNameEn = "Kareem",
            FirstNameAr = "بلال",
            LastNameAr = "كريم",
            DateOfBirth = new DateOnly(2014, 5, 12),
            Gender = "Male",
            IsMinor = true,
            Status = "Active",
        };
        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athlete.Id,
            OfferingId = offering.Id,
            EnrollmentDate = new DateOnly(2026, 2, 1),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Paid,
            PriceAmount = 1000m,
            PriceCurrency = "SAR",
        };

        await seasonRepo.AddAsync(season, CancellationToken.None);
        await programRepo.AddAsync(program, CancellationToken.None);
        await offeringRepo.AddAsync(offering, CancellationToken.None);
        await locationRepo.AddAsync(location, CancellationToken.None);
        await athleteRepo.AddAsync(athlete, CancellationToken.None);
        await enrollmentRepo.AddAsync(enrollment, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        // 1. Group quota & timezone enforcement
        var quotaFeatureChecker = Substitute.For<IFeatureChecker>();
        quotaFeatureChecker
            .IsEnabledAsync(_tenantId, "Academy.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        quotaFeatureChecker
            .GetLimitAsync(_tenantId, "Academy.MaxTrainingGroups", Arg.Any<CancellationToken>())
            .Returns(1);

        var branchReader = BuildBranchReader();
        var createGroupHandler = new CreateTrainingGroupCommandHandler(
            groupRepo,
            offeringRepo,
            unitOfWork,
            user,
            branchReader,
            quotaFeatureChecker,
            AcademyTestDoubles.AllowAllBranches()
        );

        var badTzRes = await createGroupHandler.Handle(
            new CreateTrainingGroupCommand(
                offering.Id,
                "Bad TZ Group",
                "مجموعة خاطئة",
                "BAD-TZ",
                12,
                2,
                ScheduleDaysOfWeek: [1, 3],
                ScheduleStartTime: "17:00",
                ScheduleEndTime: "18:30",
                ScheduleTimeZoneId: "Mars/Olympus_Mons"
            ),
            CancellationToken.None
        );
        badTzRes.IsFailure.Should().BeTrue();
        badTzRes.Error.Code.Should().Be("ScheduleTimeZoneId");

        var groupRes = await createGroupHandler.Handle(
            new CreateTrainingGroupCommand(
                offering.Id,
                "Squad Alpha",
                "المجموعة ألفا",
                "SQ-A",
                12,
                2,
                ScheduleDaysOfWeek: [1, 3],
                ScheduleStartTime: "17:00",
                ScheduleEndTime: "18:30",
                ScheduleTimeZoneId: "Africa/Cairo"
            ),
            CancellationToken.None
        );
        groupRes.IsSuccess.Should().BeTrue();
        groupRes.Value.ScheduleTimeZoneId.Should().Be("Africa/Cairo");

        var groupQuotaRes = await createGroupHandler.Handle(
            new CreateTrainingGroupCommand(
                offering.Id,
                "Squad Beta",
                "المجموعة بيتا",
                "SQ-B",
                12,
                2
            ),
            CancellationToken.None
        );
        groupQuotaRes.IsFailure.Should().BeTrue();
        groupQuotaRes.Error.Code.Should().Be("Quota.MaxTrainingGroups");

        // 2. Assign athlete & qualified coach
        var assignAthleteRes = await new AssignAthleteToGroupCommandHandler(
            groupRepo,
            enrollmentRepo,
            athleteRepo,
            membershipRepo,
            offeringRepo,
            unitOfWork,
            user,
            programRepo,
            seasonRepo,
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new AssignAthleteToGroupCommand(
                groupRes.Value.Id,
                enrollment.Id,
                StartDate: new DateOnly(2026, 6, 1)
            ),
            CancellationToken.None
        );
        assignAthleteRes.IsSuccess.Should().BeTrue();

        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        staffReader
            .GetByIdAsync(_tenantId, coachStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        coachStaffId,
                        _tenantId,
                        "Coach Tarek",
                        "coach@hilal.local",
                        true,
                        PersonnelSource.Hrms,
                        coachUserId
                    )
                )
            );

        staffReader
            .GetActiveBranchIdsByPersonnelAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, IReadOnlySet<Guid>>
                {
                    [coachStaffId] = new HashSet<Guid> { _branchId },
                }
            );
        var sportsContract = BuildSportsCatalogContract(coachStaffId);
        var assignCoachRes = await new AssignGroupCoachCommandHandler(
            groupRepo,
            coachRepo,
            offeringRepo,
            programRepo,
            staffReader,
            sportsContract,
            unitOfWork,
            user,
            AcademyTestDoubles.AllowAllBranches()
        ).Handle(
            new AssignGroupCoachCommand(
                groupRes.Value.Id,
                coachStaffId,
                GroupCoachRole.HeadCoach,
                AssignedDate: new DateOnly(2026, 6, 1)
            ),
            CancellationToken.None
        );
        assignCoachRes.IsSuccess.Should().BeTrue();

        // 3. Session creation -> Start -> Bulk Attendance -> Correction -> Complete -> Bilingual Encrypted Notifications
        var sessionStore = new TrainingSessionStore(ctx);
        var attendanceStore = new SessionAttendanceStore(ctx);
        var notificationService = Substitute.For<INotificationService>();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUsersWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new UserSummary(opsUserId, _tenantId, "ops.user", "ops@hilal.local", "en"),
            ]);

        var lifecycleNotifications = new SessionLifecycleNotificationService(
            ctx,
            notificationService,
            staffReader,
            userReader,
            NullLogger<SessionLifecycleNotificationService>.Instance,
            AcademyTestDoubles.PassthroughIdEncryption(),
            BuildTenantInfoResolver(isActive: true, isSuspended: false)
        );

        var sessionService = new TrainingSessionService(
            user,
            sessionStore,
            groupRepo,
            offeringRepo,
            programRepo,
            locationRepo,
            branchReader,
            staffReader,
            sportsContract,
            Substitute.For<IStringLocalizer<TrainingSessionService>>(),
            lifecycleNotifications,
            AcademyTestDoubles.AllowAllBranches()
        );

        var nowUtc = new DateTime(2026, 6, 10, 14, 0, 0, DateTimeKind.Utc);
        var sessionStartUtc = nowUtc.AddMinutes(10);
        var createSessionRes = await sessionService.CreateAsync(
            new TrainingSessionSchedule(
                groupRes.Value.Id,
                sessionStartUtc,
                sessionStartUtc.AddHours(1.5),
                "Africa/Cairo",
                "Passing drills",
                "تمارين التمرير",
                TrainingSessionLocationMode.ExternalLocation,
                location.Id,
                null,
                null,
                [coachStaffId],
                null
            ),
            CancellationToken.None
        );
        createSessionRes.IsSuccess.Should().BeTrue();

        // 15m reminder notification emits bilingual titles/bodies and encrypted session ID
        var reminderCount = await lifecycleNotifications.ProcessDueRemindersAsync(
            nowUtc,
            CancellationToken.None
        );
        reminderCount.Should().Be(2);
        await notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Upcoming Training Session")),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                coachUserId,
                _tenantId,
                NotificationCategory.Activity,
                $"/academy/sessions/enc-{createSessionRes.Value.Id:N}",
                Arg.Is<string>(m =>
                    m.Contains($"enc-{createSessionRes.Value.Id:N}")
                    && !m.Contains(createSessionRes.Value.Id.ToString())
                ),
                Arg.Any<CancellationToken>(),
                $"academy:session:{createSessionRes.Value.Id:N}:reminder15m:{sessionStartUtc:yyyyMMddHHmmss}:{coachUserId:N}",
                Arg.Is<string?>(te => !string.IsNullOrWhiteSpace(te)),
                Arg.Is<string?>(ta => !string.IsNullOrWhiteSpace(ta)),
                Arg.Is<string?>(be => !string.IsNullOrWhiteSpace(be)),
                Arg.Is<string?>(ba => !string.IsNullOrWhiteSpace(ba))
            );

        var startedRes = await sessionService.TransitionAsync(
            createSessionRes.Value.Id,
            TrainingSessionStatus.InProgress,
            createSessionRes.Value.Version,
            null,
            CancellationToken.None
        );
        startedRes.IsSuccess.Should().BeTrue();

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(sessionStartUtc.AddMinutes(5));
        var attendanceService = new SessionAttendanceService(
            user,
            staffReader,
            clock,
            sessionStore,
            attendanceStore,
            Substitute.For<IStringLocalizer<SessionAttendanceService>>(),
            AcademyTestDoubles.AllowAllBranches()
        );

        var bulkRes = await attendanceService.RecordAsync(
            startedRes.Value.Id,
            new BulkAttendanceRequest(
                startedRes.Value.Version,
                [new AttendanceEntry(athlete.Id, "Present", null)]
            ),
            CancellationToken.None
        );
        bulkRes.IsSuccess.Should().BeTrue();
        var recordedMark = Assert.Single(bulkRes.Value.Records);

        // Reload session version after bulk save and apply attendance correction
        var refreshedSessionRes = await sessionService.GetAsync(
            startedRes.Value.Id,
            CancellationToken.None
        );
        refreshedSessionRes.IsSuccess.Should().BeTrue();

        var correctedRes = await attendanceService.CorrectAsync(
            startedRes.Value.Id,
            athlete.Id,
            new CorrectAttendanceRequest(
                recordedMark.Version,
                refreshedSessionRes.Value.Version,
                "Late",
                "Arrived 10 minutes late",
                "Verified gate log timestamp"
            ),
            CancellationToken.None
        );
        correctedRes.IsSuccess.Should().BeTrue();
        correctedRes.Value.Status.Should().Be("Late");

        var historyRes = await attendanceService.HistoryAsync(
            startedRes.Value.Id,
            athlete.Id,
            CancellationToken.None
        );
        historyRes.IsSuccess.Should().BeTrue();
        var historyItem = Assert.Single(historyRes.Value);
        historyItem.Before.Status.Should().Be("Present");
        historyItem.After.Status.Should().Be("Late");
        historyItem.CorrectionReason.Should().Be("Verified gate log timestamp");

        var afterCorrectionSessionRes = await sessionService.GetAsync(
            startedRes.Value.Id,
            CancellationToken.None
        );
        afterCorrectionSessionRes.IsSuccess.Should().BeTrue();

        var completedRes = await sessionService.TransitionAsync(
            startedRes.Value.Id,
            TrainingSessionStatus.Completed,
            afterCorrectionSessionRes.Value.Version,
            null,
            CancellationToken.None
        );
        completedRes.IsSuccess.Should().BeTrue();
        completedRes.Value.Status.Should().Be("Completed");
    }

    [Fact]
    public async Task Overview_Metrics_FeesReceivables_OperationalExport_And_FeesDataTransferProvider_SatisfyContractLock()
    {
        var user = BuildFullAcademyUser();
        await using var ctx = OpenContext(user);
        var seasonRepo = new AcademyRepository<AcademySeason>(ctx);
        var programRepo = new AcademyRepository<AcademyProgram>(ctx);
        var offeringRepo = new AcademyRepository<ProgramOffering>(ctx);
        var athleteRepo = new AcademyRepository<AcademyAthlete>(ctx);
        var enrollmentRepo = new AcademyRepository<AcademyEnrollment>(ctx);
        var groupRepo = new AcademyRepository<TrainingGroup>(ctx);
        var membershipRepo = new AcademyRepository<GroupMembership>(ctx);
        var trialRepo = new AcademyRepository<AcademyTrial>(ctx);
        var sessionRepo = new AcademyRepository<TrainingSession>(ctx);
        var attendanceRepo = new AcademyRepository<SessionAttendance>(ctx);
        var unitOfWork = new AcademyUnitOfWork(ctx);

        var season = new AcademySeason
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            NameEn = "Spring 2026",
            NameAr = "ربيع 2026",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = SeasonStatus.Active,
        };
        var fbProgram = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SportId = TrialRubricPolicy.FootballSportId,
            Code = "FB-1",
            NameEn = "Football Elite",
            NameAr = "كرة قدم النخبة",
            MinAge = 10,
            MaxAge = 14,
            Level = ProgramLevel.Advanced,
            GenderCriteria = GenderCriteria.BoysOnly,
            Status = ProgramStatus.Published,
        };
        var swimProgram = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SportId = TrialRubricPolicy.SwimmingSportId,
            Code = "SW-1",
            NameEn = "Swimming Pro",
            NameAr = "السباحة للمحترفين",
            MinAge = 8,
            MaxAge = 14,
            Level = ProgramLevel.Intermediate,
            GenderCriteria = GenderCriteria.Mixed,
            Status = ProgramStatus.Published,
        };
        var fbOffering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = fbProgram.Id,
            BranchId = _branchId,
            SeasonId = season.Id,
            NameEn = "Football Elite Cohort",
            NameAr = "دفعة كرة قدم النخبة",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment,
        };
        var swimOffering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = swimProgram.Id,
            BranchId = _branchId,
            SeasonId = season.Id,
            NameEn = "Swimming Pro Cohort",
            NameAr = "دفعة السباحة للمحترفين",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            MaxCapacity = 15,
            Status = OfferingStatus.OpenForEnrollment,
        };
        var group = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OfferingId = fbOffering.Id,
            NameEn = "Elite Group A",
            NameAr = "مجموعة النخبة أ",
            Code = "EL-A",
            MinCapacity = 2,
            MaxCapacity = 10,
            ActiveMemberCount = 1,
            Status = TrainingGroupStatus.Active,
        };
        // Include CWE-1236 payload + bidi control to verify export neutralization
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ContactId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            PrimaryBranchId = _branchId,
            MembershipNumber = "ATH-00401",
            QrCodeToken = "SECRET_SHOULD_NEVER_EXPORT",
            FirstNameEn = "\u202E=CMD('calc')",
            LastNameEn = "Mansour",
            FirstNameAr = "فهد",
            LastNameAr = "منصور",
            DateOfBirth = new DateOnly(2014, 3, 1),
            Gender = "Male",
            IsMinor = true,
            Status = "Active",
        };
        var fbEnrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athlete.Id,
            OfferingId = fbOffering.Id,
            EnrollmentDate = new DateOnly(2026, 2, 1),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-SAR-001",
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };
        var swimEnrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athlete.Id,
            OfferingId = swimOffering.Id,
            EnrollmentDate = new DateOnly(2026, 2, 1),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-USD-002",
            PriceAmount = 400m,
            PriceCurrency = "USD",
        };
        var membership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = group.Id,
            EnrollmentId = fbEnrollment.Id,
            AthleteId = athlete.Id,
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
            Status = GroupMembershipStatus.Active,
        };
        var completedSession = new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            GroupId = group.Id,
            OfferingId = fbOffering.Id,
            BranchId = _branchId,
            GroupNameEn = group.NameEn,
            GroupNameAr = group.NameAr,
            OfferingNameEn = fbOffering.NameEn,
            OfferingNameAr = fbOffering.NameAr,
            StartUtc = new DateTime(2026, 5, 1, 15, 0, 0, DateTimeKind.Utc),
            EndUtc = new DateTime(2026, 5, 1, 16, 30, 0, DateTimeKind.Utc),
            TimeZoneId = "Asia/Riyadh",
            OccurrenceDate = new DateOnly(2026, 5, 1),
            LocationMode = TrainingSessionLocationMode.ExternalLocation,
            ExternalLocationId = Guid.NewGuid(),
        };
        completedSession.TryTransition(TrainingSessionStatus.InProgress, null);
        completedSession.TryTransition(TrainingSessionStatus.Completed, null);
        var attendance = new SessionAttendance
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SessionId = completedSession.Id,
            AthleteId = athlete.Id,
        };
        attendance.Record(AttendanceStatus.Present, null, _actorUserId, DateTime.UtcNow);

        await seasonRepo.AddAsync(season, CancellationToken.None);
        await programRepo.AddAsync(fbProgram, CancellationToken.None);
        await programRepo.AddAsync(swimProgram, CancellationToken.None);
        await offeringRepo.AddAsync(fbOffering, CancellationToken.None);
        await offeringRepo.AddAsync(swimOffering, CancellationToken.None);
        await groupRepo.AddAsync(group, CancellationToken.None);
        await athleteRepo.AddAsync(athlete, CancellationToken.None);
        await enrollmentRepo.AddAsync(fbEnrollment, CancellationToken.None);
        await enrollmentRepo.AddAsync(swimEnrollment, CancellationToken.None);
        await membershipRepo.AddAsync(membership, CancellationToken.None);
        await sessionRepo.AddAsync(completedSession, CancellationToken.None);
        await attendanceRepo.AddAsync(attendance, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        var idEncryption = AcademyTestDoubles.PassthroughIdEncryption();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(_tenantId, "Academy.MaxAthletes", Arg.Any<CancellationToken>())
            .Returns(500);
        featureChecker
            .GetLimitAsync(_tenantId, "Academy.MaxPrograms", Arg.Any<CancellationToken>())
            .Returns(50);
        featureChecker
            .GetLimitAsync(_tenantId, "Academy.MaxTrainingGroups", Arg.Any<CancellationToken>())
            .Returns(50);

        // 1. Overview live quotas + counts
        var overviewRes = await new GetAcademyOverviewQueryHandler(
            programRepo,
            offeringRepo,
            user,
            Substitute.For<ILocalizer>(),
            enrollmentRepo,
            trialRepo,
            featureChecker,
            AcademyTestDoubles.AllowAllBranches(),
            idEncryption,
            AcademyTestDoubles.UnrestrictedScopeGuard()
        ).Handle(new GetAcademyOverviewQuery(), CancellationToken.None);
        overviewRes.IsSuccess.Should().BeTrue();
        overviewRes.Value.MaxAthletes.Should().Be(500);
        overviewRes.Value.MaxPrograms.Should().Be(50);
        overviewRes.Value.MaxTrainingGroups.Should().Be(50);
        overviewRes.Value.TenantId.Should().Be($"enc-{_tenantId:N}");
        overviewRes.Value.ActiveProgramsCount.Should().Be(2);
        overviewRes.Value.ActiveOfferingsCount.Should().Be(2);

        // 2. Fees & Receivables (ProgramNameAr + per-currency segregation)
        var paymentId = Guid.NewGuid();
        var financeContract = Substitute.For<IFinanceContract>();
        financeContract
            .GetReceivablesBySourceReferencesAsync(
                _tenantId,
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>([
                    new FinanceReceivableDetailsDto(
                        Guid.NewGuid(),
                        "INV-SAR-001",
                        "PartiallyPaid",
                        1500m,
                        0m,
                        500m,
                        1000m,
                        "SAR",
                        athlete.ContactId,
                        athlete.ContactId,
                        "Academy",
                        "INV-SAR-001",
                        DateTime.UtcNow.AddDays(-5),
                        DateTime.UtcNow.AddDays(5),
                        false,
                        0,
                        DateTime.UtcNow,
                        [
                            new FinancePaymentAllocationSummaryDto(
                                paymentId,
                                "PAY-001",
                                500m,
                                "SAR",
                                DateTime.UtcNow,
                                "RCPT-1"
                            ),
                        ]
                    ),
                    new FinanceReceivableDetailsDto(
                        Guid.NewGuid(),
                        "INV-USD-002",
                        "Issued",
                        400m,
                        0m,
                        0m,
                        400m,
                        "USD",
                        athlete.ContactId,
                        athlete.ContactId,
                        "Academy",
                        "INV-USD-002",
                        DateTime.UtcNow.AddDays(-2),
                        DateTime.UtcNow.AddDays(10),
                        false,
                        0,
                        DateTime.UtcNow,
                        Array.Empty<FinancePaymentAllocationSummaryDto>()
                    ),
                ])
            );

        var feesHandler = new GetAcademyFeesReceivablesQueryHandler(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            financeContract,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );
        var feesRes = await feesHandler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );
        feesRes.IsSuccess.Should().BeTrue();
        feesRes.Value.Items.Should().HaveCount(2);
        feesRes
            .Value.Items.Should()
            .Contain(i =>
                i.ProgramNameAr == "كرة قدم النخبة"
                && i.Allocations.Any(a => a.PaymentId == paymentId)
            );
        feesRes.Value.Items.Should().Contain(i => i.ProgramNameAr == "السباحة للمحترفين");
        feesRes.Value.Summaries.Should().HaveCount(2);
        feesRes
            .Value.Summaries.Single(s => s.CurrencyCode == "SAR")
            .TotalOutstanding.Should()
            .Be(1000m);
        feesRes
            .Value.Summaries.Single(s => s.CurrencyCode == "USD")
            .TotalOutstanding.Should()
            .Be(400m);

        // 3. Operational Metrics (bilingual SportNameAr, OfferingNameAr, multi-sport dedup, live SessionMetrics)
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                feesHandler.Handle(
                    ci.ArgAt<GetAcademyFeesReceivablesQuery>(0),
                    ci.ArgAt<CancellationToken>(1)
                )
            );

        var metricsRes = await new GetAcademyOperationalMetricsQueryHandler(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            seasonRepo,
            groupRepo,
            membershipRepo,
            trialRepo,
            athleteRepo,
            mediator,
            user,
            BuildSportsCatalogContract(),
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            sessionRepo,
            attendanceRepo
        ).Handle(new GetAcademyOperationalMetricsQuery(), CancellationToken.None);

        metricsRes.IsSuccess.Should().BeTrue();
        var metrics = metricsRes.Value;
        metrics.TotalUniqueAthletes.Should().Be(1);
        metrics.MultiSportAthletesCount.Should().Be(1);
        metrics.ActiveEnrollmentsCount.Should().Be(2);
        metrics
            .EnrollmentsBySport.Should()
            .Contain(s => s.SportNameEn == "Football" && s.SportNameAr == "كرة القدم");
        metrics
            .EnrollmentsBySport.Should()
            .Contain(s => s.SportNameEn == "Swimming" && s.SportNameAr == "السباحة");
        metrics
            .GroupCapacityUtilization.Groups.Should()
            .ContainSingle(g => g.OfferingNameAr == "دفعة كرة قدم النخبة");
        metrics.SessionMetrics.Should().NotBeNull();
        metrics.SessionMetrics!.Status.Should().Be("INTEGRATED");
        metrics.SessionMetrics.TotalCompletedSessions.Should().Be(1);
        metrics.SessionMetrics.AttendanceRatePercent.Should().Be(100.0m);

        // 4. Operational Report Dataset Export (unknown dataset 422, per-dataset PBAC 403, encrypted IDs + CsvFormulaGuard)
        var overviewOnlyUser = FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_actorUserId)
            .WithPermissions("academy-overview.view", "branches.scope-override");
        var exportProviderDenied = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            groupRepo,
            membershipRepo,
            trialRepo,
            overviewOnlyUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            idEncryption
        );
        var invalidDatasetRes = await exportProviderDenied.BuildAsync(
            "payments",
            branchId: null,
            programId: null,
            seasonId: null,
            locale: "en",
            format: Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        invalidDatasetRes.IsFailure.Should().BeTrue();
        invalidDatasetRes.Error.Code.Should().Be("Academy.Export.InvalidDataset");

        var missingDatasetPermRes = await exportProviderDenied.BuildAsync(
            "athletes",
            branchId: null,
            programId: null,
            seasonId: null,
            locale: "en",
            format: Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        missingDatasetPermRes.IsFailure.Should().BeTrue();
        missingDatasetPermRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var exportProviderFull = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            groupRepo,
            membershipRepo,
            trialRepo,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            idEncryption
        );
        var datasetRes = await exportProviderFull.BuildAsync(
            "athletes",
            branchId: null,
            programId: null,
            seasonId: null,
            locale: "en",
            format: Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        datasetRes.IsSuccess.Should().BeTrue();
        var renderer = new Core.Infrastructure.Documents.DocumentRenderEngine(
            new Core.Infrastructure.Documents.QuestPdfDocumentRenderer(),
            new Core.Infrastructure.DataExchange.SpreadsheetStreamEngine()
        );
        var renderedCsv = await renderer.RenderReportAsync(
            datasetRes.Value,
            Core.Application.Documents.DocumentBrandContext.CreateScripeDefault(),
            Core.Application.Documents.DocumentFormat.Csv,
            CancellationToken.None
        );
        var csvText = Encoding.UTF8.GetString(renderedCsv.Content);
        csvText.Should().Contain($"enc-{athlete.Id:N}");
        csvText.Should().NotContain(athlete.Id.ToString());
        csvText.Should().NotContain("\u202E");
        csvText.Should().Contain("'=CMD('calc')");

        // 5. AcademyFeesReceivableDataExchangeProvider (ExportOnly + encrypted IDs + CsvFormulaGuard)
        var feesProvider = new AcademyFeesReceivableDataExchangeProvider(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            programRepo,
            financeContract,
            AcademyTestDoubles.AllowAllBranches(),
            idEncryption,
            AcademyTestDoubles.UnrestrictedFieldsResolver()
        );
        var descriptor = await feesProvider.GetDescriptorAsync(_tenantId, CancellationToken.None);
        descriptor.EntityKey.Should().Be("academy.fees-receivable");
        descriptor.SupportedModes.Should().BeEmpty();

        var importErrors = await feesProvider.ValidateRowAsync(
            new DataExchangeRowPayload(
                "Data",
                2,
                null,
                new Dictionary<string, string?>(),
                new Dictionary<string, Guid>()
            ),
            new DataExchangeExecutionContext(
                _tenantId,
                _actorUserId,
                Guid.NewGuid(),
                DataExchangeImportMode.Insert,
                new HashSet<string>(),
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                false,
                null,
                CancellationToken.None
            )
        );
        importErrors.Should().ContainSingle(e => e.ErrorCode == "DataTransfer.ExportOnly");

        var exportedRows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in feesProvider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    _tenantId,
                    null,
                    null,
                    null,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            )
        )
        {
            exportedRows.Add(row);
        }
        exportedRows.Should().HaveCount(2);
        exportedRows
            .Should()
            .OnlyContain(r => r["EnrollmentId"]!.StartsWith("enc-", StringComparison.Ordinal));
        exportedRows
            .First(r => r["PriceCurrency"] == "SAR")["AthleteNameEn"]
            .Should()
            .StartWith("'=CMD(");
    }

    private PostgreSqlAcademyDbContext OpenContext(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;
        return new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" },
            currentUser
        );
    }

    private FakeCurrentUser BuildFullAcademyUser() =>
        FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_actorUserId)
            .WithPermissions(
                "academy-overview.view",
                "academy-programs.view",
                "academy-programs.create",
                "academy-programs.update",
                "academy-offerings.view",
                "academy-offerings.create",
                "academy-locations.view",
                "academy-locations.create",
                "academy-athletes.view",
                "academy-athletes.create",
                "academy-athletes.update",
                "academy-trials.view",
                "academy-trials.create",
                "academy-trials.review",
                "academy-trials.update",
                "academy-enrollments.view",
                "academy-enrollments.create",
                "academy-enrollments.update",
                "academy-enrollments.override",
                "academy-enrollments.commercial-override",
                "academy-groups.view",
                "academy-groups.create",
                "academy-groups.update",
                "academy-sessions.view",
                "academy-sessions.view-all",
                "academy-sessions.create",
                "academy-sessions.update",
                "academy-attendance.view",
                "academy-attendance.record",
                "academy-attendance.override",
                "academy-safeguarding.view",
                "branches.scope-override"
            )
            .WithScope("academy-sessions.view", "all_branches")
            .WithScope("academy-sessions.update", "all_branches")
            .WithScope("academy-attendance.view", "all_branches")
            .WithScope("academy-attendance.record", "all_branches")
            .WithScope("academy-attendance.override", "all_branches");

    private ISportsCoreContract BuildSportsCatalogContract(Guid? coachStaffId = null)
    {
        var football = new SportDto(
            TrialRubricPolicy.FootballSportId,
            "FOOTBALL",
            "Football",
            "كرة القدم",
            null,
            null,
            true
        );
        var swimming = new SportDto(
            TrialRubricPolicy.SwimmingSportId,
            "SWIMMING",
            "Swimming",
            "السباحة",
            null,
            null,
            true
        );
        var profileId = Guid.NewGuid();

        var sports = Substitute.For<ISportsCoreContract>();
        sports
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(Result.Success<IReadOnlyList<SportDto>>([football, swimming]))
            );
        sports
            .GetSportByIdAsync(TrialRubricPolicy.FootballSportId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success<SportDto?>(football)));
        sports
            .GetSportByIdAsync(TrialRubricPolicy.SwimmingSportId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success<SportDto?>(swimming)));
        sports
            .GetDisciplinesBySportAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<DisciplineDto>>(Array.Empty<DisciplineDto>())
                )
            );
        sports
            .GetOrCreateAthleteProfileAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new AthleteProfileDto(
                            profileId,
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(0),
                            true,
                            Array.Empty<AthleteSportParticipationDto>()
                        )
                    )
                )
            );
        sports
            .AddSportParticipationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new AthleteSportParticipationDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(2),
                            ci.ArgAt<Guid>(2) == TrialRubricPolicy.SwimmingSportId
                                ? "Swimming"
                                : "Football",
                            ci.ArgAt<Guid>(2) == TrialRubricPolicy.SwimmingSportId
                                ? "السباحة"
                                : "كرة القدم",
                            ci.ArgAt<Guid?>(3),
                            null,
                            null,
                            ci.ArgAt<string?>(4) ?? "Beginner",
                            ci.ArgAt<DateOnly>(5),
                            true
                        )
                    )
                )
            );
        sports
            .GetPublicAthleteSportsAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<PublicAthleteSportDto>>([
                        new PublicAthleteSportDto("Football", "كرة القدم", null, null),
                    ])
                )
            );
        sports
            .GetAthleteParticipationsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );
        sports
            .GetAthleteParticipationsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );

        if (coachStaffId.HasValue)
        {
            var coachProfile = new CoachSportProfileDto(
                Guid.NewGuid(),
                coachStaffId.Value,
                _tenantId,
                TrialRubricPolicy.FootballSportId,
                "Football",
                "كرة القدم",
                null,
                null,
                null,
                "UEFA-A",
                "LIC-001",
                new DateOnly(2028, 12, 31),
                true
            );
            sports
                .GetCoachProfilesAsync(coachStaffId.Value, _tenantId, Arg.Any<CancellationToken>())
                .Returns(
                    Task.FromResult(
                        Result.Success<IReadOnlyList<CoachSportProfileDto>>([coachProfile])
                    )
                );
            sports
                .IsCoachQualifiedForSportAsync(
                    _tenantId,
                    coachStaffId.Value,
                    TrialRubricPolicy.FootballSportId,
                    Arg.Any<Guid?>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(Task.FromResult(Result.Success(true)));
        }

        return sports;
    }

    private IContactsContract BuildContactContract()
    {
        var contact = Substitute.For<IContactsContract>();
        contact
            .GetOrCreatePersonContactAsync(
                _tenantId,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly?>(),
                Arg.Any<bool>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(Result.Success(Guid.NewGuid())));
        contact
            .EnsureGuardianRelationshipAsync(
                _tenantId,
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
        return contact;
    }

    private ITenantInfoResolver BuildTenantInfoResolver(bool isActive, bool isSuspended)
    {
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetByIdAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    _tenantId,
                    "Hilal Club",
                    "HILAL",
                    CompanyName: "Hilal Sports Club",
                    IsActive: isActive,
                    IsSuspended: isSuspended,
                    IsDeleted: false
                )
            );
        return resolver;
    }

    private IBranchOperationsReader BuildBranchReader()
    {
        var reader = Substitute.For<IBranchOperationsReader>();
        reader
            .GetActiveByIdAsync(_tenantId, _branchId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new BranchOperationsSummary(
                        _branchId,
                        _tenantId,
                        "Riyadh Main Branch",
                        "Africa/Cairo"
                    )
                )
            );
        return reader;
    }

    private static ICatalogPricingContract BuildPricingContract(decimal amount, string currency)
    {
        var pricing = Substitute.For<ICatalogPricingContract>();
        pricing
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
                            amount,
                            currency,
                            DateTime.UtcNow.AddDays(7),
                            true
                        )
                    )
                )
            );
        return pricing;
    }

    private static IFinanceContract BuildFinanceContract()
    {
        var finance = Substitute.For<IFinanceContract>();
        finance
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
                            "INV-2026-0001",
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
        return finance;
    }
}
