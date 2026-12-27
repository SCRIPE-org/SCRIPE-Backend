using System.Linq.Expressions;
using System.Text;
using Academy.Application.Abstractions;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Reporting;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using NSubstitute;
using Xunit;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Academy.Application.Tests.Analytics;

public class AcademyExportSecurityTests
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepo = Substitute.For<
        IAcademyRepository<AcademyEnrollment>
    >();
    private readonly IAcademyRepository<ProgramOffering> _offeringRepo = Substitute.For<
        IAcademyRepository<ProgramOffering>
    >();
    private readonly IAcademyRepository<AcademyProgram> _programRepo = Substitute.For<
        IAcademyRepository<AcademyProgram>
    >();
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepo = Substitute.For<
        IAcademyRepository<AcademyAthlete>
    >();
    private readonly IAcademyRepository<TrainingGroup> _groupRepo = Substitute.For<
        IAcademyRepository<TrainingGroup>
    >();
    private readonly IAcademyRepository<GroupMembership> _membershipRepo = Substitute.For<
        IAcademyRepository<GroupMembership>
    >();
    private readonly IAcademyRepository<AcademyTrial> _trialRepo = Substitute.For<
        IAcademyRepository<AcademyTrial>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();

    public AcademyExportSecurityTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.HasPermission("academy-athletes.view").Returns(true);
        _currentUser.HasPermission("academy-enrollments.view").Returns(true);

        var offering = new ProgramOffering
        {
            Id = _offeringId,
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = _branchId,
            NameEn = "Test Offering",
            Status = OfferingStatus.OpenForEnrollment,
        };

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Test Program",
            Status = ProgramStatus.Published,
        };

        _offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offering });

        _programRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyProgram> { program });
    }

    [Fact]
    public async Task A8_04_ShouldSanitizeCsvFormulaInjectionCharacters()
    {
        // Arrange: Athlete name containing formula injection payloads
        var maliciousAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "=cmd|'/c calc'!A0",
            LastNameEn = "+2+5",
            FirstNameAr = "@SUM(1,2)",
            LastNameAr = "-10-20",
            DateOfBirth = new DateOnly(2012, 1, 1),
            Gender = "Mixed",
            MedicalClearanceSigned = true,
            Status = "Active",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = maliciousAthlete.Id,
            OfferingId = _offeringId,
            Status = EnrollmentStatus.Active,
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment> { enrollment });

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { maliciousAthlete });

        var provider = CreateProvider(
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        // Act
        var csvResult = await RenderDatasetAsync(provider, "athletes", CoreDocumentFormat.Csv);

        // Assert
        csvResult.IsSuccess.Should().BeTrue();
        var csvText = Encoding.UTF8.GetString(csvResult.Value.Content);

        // Raw malicious formula characters MUST be neutralized with single quote prefix
        csvText.Should().Contain("\"'=cmd|'/c calc'!A0\"");
        csvText.Should().Contain("\"'+2+5\"");
        csvText.Should().Contain("\"'@SUM(1,2)\"");
        csvText.Should().Contain("\"'-10-20\"");
    }

    [Fact]
    public async Task A8_04_ShouldMaskSensitiveMinorPiiInAthleteExport()
    {
        // Arrange: Minor athlete with guardian phone and medical notes
        var minorAthlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Al-Nasser",
            FirstNameAr = "يوسف",
            LastNameAr = "الناصر",
            DateOfBirth = new DateOnly(2014, 5, 12),
            IsMinor = true,
            GuardianName = "Fahad Al-Nasser",
            GuardianPhone = "+966501234567",
            MedicalNotes = "Severe asthma requires inhaler on bench",
            MedicalClearanceSigned = true,
            Status = "Active",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = minorAthlete.Id,
            OfferingId = _offeringId,
            Status = EnrollmentStatus.Active,
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment> { enrollment });

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { minorAthlete });

        var provider = CreateProvider(
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        // Act
        var result = await RenderDatasetAsync(provider, "athletes", CoreDocumentFormat.Csv);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var csvText = Encoding.UTF8.GetString(result.Value.Content);

        // Invariant: Minor guardian phone and sensitive medical notes MUST NOT leak in export
        csvText.Should().NotContain("+966501234567");
        csvText.Should().NotContain("Severe asthma");
        csvText.Should().NotContain("Fahad Al-Nasser");

        // Allowed aggregate metadata only
        csvText.Should().Contain("Yousef");
        csvText.Should().Contain("Al-Nasser");
        csvText.Should().Contain("2014");
        csvText.Should().Contain("Signed");
    }

    [Fact]
    public async Task A8_04_ShouldIncludeUtf8BomForExcelCompatibility()
    {
        // Arrange
        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete>());

        var provider = CreateProvider(
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        // Act
        var result = await RenderDatasetAsync(provider, "athletes", CoreDocumentFormat.Csv);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var bytes = result.Value.Content;

        // UTF-8 BOM is 0xEF, 0xBB, 0xBF
        bytes.Length.Should().BeGreaterThanOrEqualTo(3);
        bytes[0].Should().Be(0xEF);
        bytes[1].Should().Be(0xBB);
        bytes[2].Should().Be(0xBF);
    }

    [Fact]
    public async Task A8_06_Export_WhenBranchIdOmitted_ShouldExportOnlyAuthorizedBranchSet()
    {
        // Arrange
        var branchAuthorizedId = Guid.NewGuid();
        var branchUnauthorizedId = Guid.NewGuid();

        var offAuthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = branchAuthorizedId,
            NameEn = "Football Authorized Branch",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment,
        };
        var offUnauthorized = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = branchUnauthorizedId,
            NameEn = "Football Unauthorized Branch",
            MaxCapacity = 20,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offAuthorized, offUnauthorized });

        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsOperationalUser.Returns(false);
        branchRestrictedUser.IsSuperUser.Returns(false);
        branchRestrictedUser.IsSystemProtectedUser.Returns(false);
        branchRestrictedUser.HasRole(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission("academy-enrollments.view").Returns(true);
        branchRestrictedUser.GetClaim("branch_id").Returns(branchAuthorizedId.ToString());

        var enrollments = new List<AcademyEnrollment>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offAuthorized.Id,
                AthleteId = Guid.NewGuid(),
                Status = EnrollmentStatus.Active,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OfferingId = offUnauthorized.Id,
                AthleteId = Guid.NewGuid(),
                Status = EnrollmentStatus.Active,
            },
        };

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<AcademyEnrollment, bool>>>().Compile();
                return enrollments.Where(predicate).ToList();
            });

        var provider = new AcademyOperationalReportDatasetProvider(
            enrollmentRepo,
            offeringRepo,
            _programRepo,
            _athleteRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            branchRestrictedUser,
            AcademyTestDoubles.SingleBranchScope(branchAuthorizedId),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        // Act: Export enrollments without specifying BranchId
        var result = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                _tenantId,
                Guid.NewGuid(),
                Filters: new Dictionary<string, string> { ["dataset"] = "enrollments" },
                RequestedFormat: CoreDocumentFormat.Csv
            ),
            CancellationToken.None
        );

        // Assert: Only 1 row exported (the authorized branch enrollment)
        result.IsSuccess.Should().BeTrue();
        result.Value.Sections!.Single().Rows.Count.Should().Be(1);
    }

    private AcademyOperationalReportDatasetProvider CreateProvider(
        ICurrentUser user,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentGuard,
        IRestrictedFieldsResolver restrictedResolver,
        IIdEncryptionService idEncryption
    ) =>
        new(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _groupRepo,
            _membershipRepo,
            _trialRepo,
            user,
            scopeResolver,
            assignmentGuard,
            restrictedResolver,
            idEncryption
        );

    private async Task<Result<GeneratedDocumentFile>> RenderDatasetAsync(
        AcademyOperationalReportDatasetProvider provider,
        string dataset,
        CoreDocumentFormat format
    )
    {
        var modelResult = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                _tenantId,
                Guid.NewGuid(),
                Filters: new Dictionary<string, string> { ["dataset"] = dataset },
                RequestedFormat: format
            ),
            CancellationToken.None
        );
        if (modelResult.IsFailure)
            return Result.Failure<GeneratedDocumentFile>(modelResult.Error);

        var renderer = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );
        var rendered = await renderer.RenderReportAsync(
            modelResult.Value,
            DocumentBrandContext.CreateScripeDefault(),
            format,
            CancellationToken.None
        );
        return Result.Success(rendered);
    }
}
