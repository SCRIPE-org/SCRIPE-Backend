using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Finance;

public class AcademyFeesReceivablesTests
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
    private readonly IFinanceContract _financeContract = Substitute.For<IFinanceContract>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId1 = Guid.NewGuid();
    private readonly Guid _branchId2 = Guid.NewGuid();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Guid _offeringId1 = Guid.NewGuid();
    private readonly Guid _offeringId2 = Guid.NewGuid();
    private readonly Guid _athleteId1 = Guid.NewGuid();
    private readonly Guid _athleteId2 = Guid.NewGuid();
    private readonly Guid _athleteId3 = Guid.NewGuid();

    public AcademyFeesReceivablesTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _currentUser.IsOperationalUser.Returns(true);

        var program = new AcademyProgram
        {
            Id = _programId,
            TenantId = _tenantId,
            NameEn = "Elite Football Program",
            NameAr = "برنامج كرة القدم المتميز",
            Status = ProgramStatus.Published,
        };

        var offering1 = new ProgramOffering
        {
            Id = _offeringId1,
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = _branchId1,
            NameEn = "Football U14 Term 1",
            NameAr = "كرة قدم تحت 14 سنة",
            MaxCapacity = 20,
            EnrolledCount = 2,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var offering2 = new ProgramOffering
        {
            Id = _offeringId2,
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = _branchId2,
            NameEn = "Football U16 Branch 2",
            NameAr = "كرة قدم تحت 16 سنة فرع 2",
            MaxCapacity = 15,
            EnrolledCount = 1,
            Status = OfferingStatus.OpenForEnrollment,
        };

        var athlete1 = new AcademyAthlete
        {
            Id = _athleteId1,
            TenantId = _tenantId,
            FirstNameEn = "Yousef",
            LastNameEn = "Al-Nasser",
            FirstNameAr = "يوسف",
            LastNameAr = "الناصر",
            DateOfBirth = new DateOnly(2010, 5, 12),
            MedicalClearanceSigned = true,
            Status = "Active",
        };

        var athlete2 = new AcademyAthlete
        {
            Id = _athleteId2,
            TenantId = _tenantId,
            FirstNameEn = "Sami",
            LastNameEn = "Khadra",
            FirstNameAr = "سامي",
            LastNameAr = "خضرة",
            DateOfBirth = new DateOnly(2011, 2, 20),
            MedicalClearanceSigned = true,
            Status = "Active",
        };

        var athlete3 = new AcademyAthlete
        {
            Id = _athleteId3,
            TenantId = _tenantId,
            FirstNameEn = "Tariq",
            LastNameEn = "Mansour",
            FirstNameAr = "طارق",
            LastNameAr = "منصور",
            DateOfBirth = new DateOnly(2010, 9, 15),
            MedicalClearanceSigned = true,
            Status = "Active",
        };

        _offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ProgramOffering> { offering1, offering2 });

        _programRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyProgram> { program });

        _athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyAthlete> { athlete1, athlete2, athlete3 });
    }

    [Fact]
    public async Task A7_01_And_A7_02_ShouldReconcileAuthoritativeFinanceInvoiceAndDistinguishStates()
    {
        // Arrange
        var enrollmentPaid = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId1,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 1, 10),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-2026-0001",
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        var enrollmentOverdue = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId2,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 1, 15),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-2026-0002",
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        var enrollmentWaived = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId3,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 1, 20),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Waived,
            Notes = "[COMMERCIAL-WAIVER]: Sibling scholarship approved",
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<AcademyEnrollment> { enrollmentPaid, enrollmentOverdue, enrollmentWaived }
            );

        var financeDetails1 = new FinanceReceivableDetailsDto(
            InvoiceId: Guid.NewGuid(),
            InvoiceNumber: "INV-2026-0001",
            Status: "Paid",
            TotalAmount: 1500m,
            AdjustmentAmount: 0m,
            PaidAmount: 1500m,
            OutstandingAmount: 0m,
            CurrencyCode: "SAR",
            CustomerContactId: Guid.NewGuid(),
            PayerContactId: Guid.NewGuid(),
            Source: "AcademyEnrollment",
            SourceReference: $"academy-enrollment:{enrollmentPaid.Id:N}",
            IssuedAtUtc: DateTime.UtcNow.AddDays(-20),
            DueAtUtc: DateTime.UtcNow.AddDays(10),
            IsOverdue: false,
            DaysOverdue: 0,
            AsOfUtc: DateTime.UtcNow,
            Allocations: new List<FinancePaymentAllocationSummaryDto>
            {
                new FinancePaymentAllocationSummaryDto(
                    Guid.NewGuid(),
                    "PAY-001",
                    1500m,
                    "SAR",
                    DateTime.UtcNow.AddDays(-15),
                    "REC-001"
                ),
            }
        );

        var financeDetails2 = new FinanceReceivableDetailsDto(
            InvoiceId: Guid.NewGuid(),
            InvoiceNumber: "INV-2026-0002",
            Status: "Issued",
            TotalAmount: 1500m,
            AdjustmentAmount: 0m,
            PaidAmount: 0m,
            OutstandingAmount: 1500m,
            CurrencyCode: "SAR",
            CustomerContactId: Guid.NewGuid(),
            PayerContactId: Guid.NewGuid(),
            Source: "AcademyEnrollment",
            SourceReference: $"academy-enrollment:{enrollmentOverdue.Id:N}",
            IssuedAtUtc: DateTime.UtcNow.AddDays(-40),
            DueAtUtc: DateTime.UtcNow.AddDays(-10),
            IsOverdue: true,
            DaysOverdue: 10,
            AsOfUtc: DateTime.UtcNow,
            Allocations: Array.Empty<FinancePaymentAllocationSummaryDto>()
        );

        _financeContract
            .GetReceivablesBySourceReferencesAsync(
                _tenantId,
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                    new List<FinanceReceivableDetailsDto> { financeDetails1, financeDetails2 }
                )
            );

        var handler = new GetAcademyFeesReceivablesQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var response = result.Value;
        response.TotalCount.Should().Be(3);

        var itemPaid = response.Items.First(i => i.EnrollmentId == enrollmentPaid.Id);
        itemPaid.BillingStatus.Should().Be("Paid");
        itemPaid.PaidAmount.Should().Be(1500m);
        itemPaid.OutstandingAmount.Should().Be(0m);
        itemPaid.Allocations.Should().HaveCount(1);
        itemPaid.Allocations[0].ReceiptNumber.Should().Be("REC-001");

        var itemOverdue = response.Items.First(i => i.EnrollmentId == enrollmentOverdue.Id);
        itemOverdue.BillingStatus.Should().Be("Overdue");
        itemOverdue.IsOverdue.Should().BeTrue();
        itemOverdue.DaysOverdue.Should().Be(10);
        itemOverdue.OutstandingAmount.Should().Be(1500m);

        var itemWaived = response.Items.First(i => i.EnrollmentId == enrollmentWaived.Id);
        itemWaived.BillingStatus.Should().Be("Waived");
        itemWaived.TotalInvoicedAmount.Should().Be(0m);
        itemWaived.PaidAmount.Should().Be(0m);
        itemWaived.OutstandingAmount.Should().Be(0m);
        itemWaived.FinanceInvoiceStatus.Should().BeNull(); // No fake Finance invoice invented!
        itemWaived.Notes.Should().Contain("Sibling scholarship approved");
    }

    [Fact]
    public async Task A7_04_ShouldSegregateTotalsByCurrencyWithoutBlending()
    {
        // Arrange: enrollments in SAR and USD
        var enrollmentSar = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId1,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 1, 10),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-SAR-01",
            PriceAmount = 2000m,
            PriceCurrency = "SAR",
        };

        var enrollmentUsd = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId2,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 1, 10),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-USD-01",
            PriceAmount = 500m,
            PriceCurrency = "USD",
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment> { enrollmentSar, enrollmentUsd });

        var sarDetails = new FinanceReceivableDetailsDto(
            Guid.NewGuid(),
            "INV-SAR-01",
            "Issued",
            2000m,
            0m,
            500m,
            1500m,
            "SAR",
            Guid.NewGuid(),
            Guid.NewGuid(),
            "AcademyEnrollment",
            "ref1",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(10),
            false,
            0,
            DateTime.UtcNow,
            Array.Empty<FinancePaymentAllocationSummaryDto>()
        );

        var usdDetails = new FinanceReceivableDetailsDto(
            Guid.NewGuid(),
            "INV-USD-01",
            "Paid",
            500m,
            0m,
            500m,
            0m,
            "USD",
            Guid.NewGuid(),
            Guid.NewGuid(),
            "AcademyEnrollment",
            "ref2",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(10),
            false,
            0,
            DateTime.UtcNow,
            Array.Empty<FinancePaymentAllocationSummaryDto>()
        );

        _financeContract
            .GetReceivablesBySourceReferencesAsync(
                _tenantId,
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                    new List<FinanceReceivableDetailsDto> { sarDetails, usdDetails }
                )
            );

        var handler = new GetAcademyFeesReceivablesQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        var summaries = result.Value.Summaries;
        summaries.Should().HaveCount(2);

        var sarSummary = summaries.First(s => s.CurrencyCode == "SAR");
        sarSummary.TotalInvoiced.Should().Be(2000m);
        sarSummary.TotalPaid.Should().Be(500m);
        sarSummary.TotalOutstanding.Should().Be(1500m);

        var usdSummary = summaries.First(s => s.CurrencyCode == "USD");
        usdSummary.TotalInvoiced.Should().Be(500m);
        usdSummary.TotalPaid.Should().Be(500m);
        usdSummary.TotalOutstanding.Should().Be(0m);
    }

    [Fact]
    public async Task A7_05_ShouldFailClosedWhenAccessingUnauthorizedBranch()
    {
        // Arrange
        var unauthorizedUser = Substitute.For<ICurrentUser>();
        unauthorizedUser.TenantId.Returns(_tenantId);
        unauthorizedUser.CanAccessTenant(_tenantId).Returns(true);
        unauthorizedUser.IsOperationalUser.Returns(false);
        unauthorizedUser.IsSuperUser.Returns(false);
        unauthorizedUser.IsSystemProtectedUser.Returns(false);
        unauthorizedUser.HasRole(Arg.Any<string>()).Returns(false);
        unauthorizedUser.HasPermission(Arg.Any<string>()).Returns(false);
        unauthorizedUser.GetClaim("branch_id").Returns(Guid.NewGuid().ToString());

        var handler = new GetAcademyFeesReceivablesQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            unauthorizedUser,
            AcademyTestDoubles.SingleBranchScope(Guid.NewGuid()),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

        // Act: try accessing branch 1 which user is not assigned to
        var result = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BranchId: _branchId1),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task A7_03_InstallmentContractGap_ShouldExposeHonestBlockedDisclosures()
    {
        // Arrange
        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());

        var handler = new GetAcademyFeesReceivablesQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

        // Act
        var result = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.BlockedCapabilities.Should().Contain(c => c.Contains("InstallmentSchedules"));
    }

    [Fact]
    public async Task A7_06_WhenBranchIdOmitted_ShouldAggregateOnlyAuthorizedBranchSet()
    {
        // Arrange: User is restricted to Branch 1
        var branchRestrictedUser = Substitute.For<ICurrentUser>();
        branchRestrictedUser.TenantId.Returns(_tenantId);
        branchRestrictedUser.CanAccessTenant(_tenantId).Returns(true);
        branchRestrictedUser.IsOperationalUser.Returns(false);
        branchRestrictedUser.IsSuperUser.Returns(false);
        branchRestrictedUser.IsSystemProtectedUser.Returns(false);
        branchRestrictedUser.HasRole(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.HasPermission(Arg.Any<string>()).Returns(false);
        branchRestrictedUser.GetClaim("branch_id").Returns(_branchId1.ToString());

        var enrollment1 = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OfferingId = _offeringId1,
            AthleteId = _athleteId1,
            EnrollmentDate = new DateOnly(2026, 1, 10),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            PriceAmount = 1500m,
            PriceCurrency = "SAR",
        };
        var enrollment2 = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OfferingId = _offeringId2,
            AthleteId = _athleteId2,
            EnrollmentDate = new DateOnly(2026, 1, 10),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            PriceAmount = 2000m,
            PriceCurrency = "SAR",
        };

        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<AcademyEnrollment, bool>>>().Compile();
                return new List<AcademyEnrollment> { enrollment1, enrollment2 }
                    .Where(predicate)
                    .ToList();
            });

        _financeContract
            .GetReceivablesBySourceReferencesAsync(
                _tenantId,
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyList<FinanceReceivableDetailsDto>>(
                    new List<FinanceReceivableDetailsDto>()
                )
            );

        var handler = new GetAcademyFeesReceivablesQueryHandler(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            branchRestrictedUser,
            AcademyTestDoubles.SingleBranchScope(_branchId1),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

        // Act: Query with NO BranchId specified
        var result = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BranchId: null),
            CancellationToken.None
        );

        // Assert: Must ONLY return enrollment from Branch 1
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle(i => i.OfferingId == _offeringId1);
        result.Value.Items.Should().NotContain(i => i.OfferingId == _offeringId2);
    }

    [Fact]
    public async Task ShouldReconcileIssuedFinanceInvoiceAsInvoicedAndFilterByBillingStatus()
    {
        // Arrange
        var enrollment = CreateEnrollment(_athleteId1, "INV-HILAL-2026-00001", 500m);
        var details = CreateFinanceDetails(
            enrollment.Id,
            "INV-HILAL-2026-00001",
            status: "Issued",
            totalAmount: 500m,
            paidAmount: 0m,
            outstandingAmount: 500m
        );

        SetupReceivablesQuery(new[] { enrollment }, new[] { details });
        var handler = CreateReceivablesHandler();

        // Act
        var unfiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );
        var invoicedFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Invoiced"),
            CancellationToken.None
        );
        var unbilledFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Unbilled"),
            CancellationToken.None
        );

        // Assert
        unfiltered.IsSuccess.Should().BeTrue();
        unfiltered.Value.TotalCount.Should().Be(1);
        var item = unfiltered.Value.Items.Should().ContainSingle().Subject;
        item.BillingStatus.Should().Be("Invoiced");
        item.FinanceInvoiceStatus.Should().Be("Issued");
        item.TotalInvoicedAmount.Should().Be(500m);
        item.OutstandingAmount.Should().Be(500m);

        invoicedFiltered.IsSuccess.Should().BeTrue();
        invoicedFiltered.Value.TotalCount.Should().Be(1);
        invoicedFiltered.Value.Items.Should().ContainSingle(i => i.EnrollmentId == enrollment.Id);

        unbilledFiltered.IsSuccess.Should().BeTrue();
        unbilledFiltered.Value.TotalCount.Should().Be(0);
        unbilledFiltered.Value.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Issued")]
    [InlineData("PartiallyPaid")]
    public async Task ShouldReconcilePartiallyPaidReceivableFromAmountsAndFilterByBillingStatus(
        string rawFinanceStatus
    )
    {
        // Arrange
        var enrollment = CreateEnrollment(_athleteId2, "INV-PARTIAL-0001", 1500m);
        var details = CreateFinanceDetails(
            enrollment.Id,
            "INV-PARTIAL-0001",
            status: rawFinanceStatus,
            totalAmount: 1500m,
            paidAmount: 500m,
            outstandingAmount: 1000m
        );

        SetupReceivablesQuery(new[] { enrollment }, new[] { details });
        var handler = CreateReceivablesHandler();

        // Act
        var unfiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );
        var partialFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "PartiallyPaid"),
            CancellationToken.None
        );
        var invoicedFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Invoiced"),
            CancellationToken.None
        );

        // Assert
        unfiltered.IsSuccess.Should().BeTrue();
        var item = unfiltered.Value.Items.Should().ContainSingle().Subject;
        item.BillingStatus.Should().Be("PartiallyPaid");
        item.FinanceInvoiceStatus.Should().Be(rawFinanceStatus);
        item.PaidAmount.Should().Be(500m);
        item.OutstandingAmount.Should().Be(1000m);

        partialFiltered.IsSuccess.Should().BeTrue();
        partialFiltered.Value.TotalCount.Should().Be(1);
        partialFiltered.Value.Items.Should().ContainSingle(i => i.EnrollmentId == enrollment.Id);

        invoicedFiltered.IsSuccess.Should().BeTrue();
        invoicedFiltered.Value.TotalCount.Should().Be(0);
        invoicedFiltered.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ShouldNormalizeCreditBalanceDraftAndVoidedFinanceStatuses()
    {
        // Arrange
        var creditEnrollment = CreateEnrollment(_athleteId1, "INV-CREDIT-0001", 1500m);
        var draftEnrollment = CreateEnrollment(_athleteId2, "INV-DRAFT-0001", 1500m);
        var voidedEnrollment = CreateEnrollment(_athleteId3, "INV-VOID-0001", 1500m);

        var creditDetails = CreateFinanceDetails(
            creditEnrollment.Id,
            "INV-CREDIT-0001",
            status: "CreditBalance",
            totalAmount: 1500m,
            paidAmount: 1600m,
            outstandingAmount: 0m
        );

        var draftDetails = CreateFinanceDetails(
            draftEnrollment.Id,
            "INV-DRAFT-0001",
            status: "Draft",
            totalAmount: 1500m,
            paidAmount: 0m,
            outstandingAmount: 1500m
        );

        var voidedDetails = CreateFinanceDetails(
            voidedEnrollment.Id,
            "INV-VOID-0001",
            status: "Voided",
            totalAmount: 1500m,
            paidAmount: 0m,
            outstandingAmount: 0m
        );

        SetupReceivablesQuery(
            new[] { creditEnrollment, draftEnrollment, voidedEnrollment },
            new[] { creditDetails, draftDetails, voidedDetails }
        );
        var handler = CreateReceivablesHandler();

        // Act
        var unfiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );
        var paidFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Paid"),
            CancellationToken.None
        );
        var unbilledFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Unbilled"),
            CancellationToken.None
        );
        var voidedFiltered = await handler.Handle(
            new GetAcademyFeesReceivablesQuery(BillingStatus: "Voided"),
            CancellationToken.None
        );

        // Assert
        unfiltered.IsSuccess.Should().BeTrue();
        unfiltered.Value.TotalCount.Should().Be(3);

        var creditItem = unfiltered.Value.Items.First(i => i.EnrollmentId == creditEnrollment.Id);
        creditItem.BillingStatus.Should().Be("Paid");
        creditItem.FinanceInvoiceStatus.Should().Be("CreditBalance");

        var draftItem = unfiltered.Value.Items.First(i => i.EnrollmentId == draftEnrollment.Id);
        draftItem.BillingStatus.Should().Be("Unbilled");
        draftItem.FinanceInvoiceStatus.Should().Be("Draft");

        var voidedItem = unfiltered.Value.Items.First(i => i.EnrollmentId == voidedEnrollment.Id);
        voidedItem.BillingStatus.Should().Be("Voided");
        voidedItem.FinanceInvoiceStatus.Should().Be("Voided");

        paidFiltered.IsSuccess.Should().BeTrue();
        paidFiltered.Value.Items.Should().ContainSingle(i => i.EnrollmentId == creditEnrollment.Id);

        unbilledFiltered.IsSuccess.Should().BeTrue();
        unbilledFiltered
            .Value.Items.Should()
            .ContainSingle(i => i.EnrollmentId == draftEnrollment.Id);

        voidedFiltered.IsSuccess.Should().BeTrue();
        voidedFiltered
            .Value.Items.Should()
            .ContainSingle(i => i.EnrollmentId == voidedEnrollment.Id);
    }

    private GetAcademyFeesReceivablesQueryHandler CreateReceivablesHandler() =>
        new(
            _enrollmentRepo,
            _offeringRepo,
            _programRepo,
            _athleteRepo,
            _financeContract,
            _currentUser,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard()
        );

    private AcademyEnrollment CreateEnrollment(
        Guid athleteId,
        string invoiceReference,
        decimal priceAmount
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = athleteId,
            OfferingId = _offeringId1,
            EnrollmentDate = new DateOnly(2026, 9, 1),
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = invoiceReference,
            PriceAmount = priceAmount,
            PriceCurrency = "SAR",
        };

    private static FinanceReceivableDetailsDto CreateFinanceDetails(
        Guid enrollmentId,
        string invoiceNumber,
        string status,
        decimal totalAmount,
        decimal paidAmount,
        decimal outstandingAmount,
        bool isOverdue = false
    ) =>
        new(
            InvoiceId: Guid.NewGuid(),
            InvoiceNumber: invoiceNumber,
            Status: status,
            TotalAmount: totalAmount,
            AdjustmentAmount: 0m,
            PaidAmount: paidAmount,
            OutstandingAmount: outstandingAmount,
            CurrencyCode: "SAR",
            CustomerContactId: Guid.NewGuid(),
            PayerContactId: Guid.NewGuid(),
            Source: "AcademyEnrollment",
            SourceReference: $"academy-enrollment:{enrollmentId:N}",
            IssuedAtUtc: DateTime.UtcNow.AddDays(-5),
            DueAtUtc: DateTime.UtcNow.AddDays(25),
            IsOverdue: isOverdue,
            DaysOverdue: 0,
            AsOfUtc: DateTime.UtcNow,
            Allocations: Array.Empty<FinancePaymentAllocationSummaryDto>()
        );

    private void SetupReceivablesQuery(
        IReadOnlyCollection<AcademyEnrollment> enrollments,
        IReadOnlyList<FinanceReceivableDetailsDto> financeDetails
    )
    {
        _enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(enrollments.ToList());

        _financeContract
            .GetReceivablesBySourceReferencesAsync(
                _tenantId,
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(financeDetails));
    }
}
