using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Reporting;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Academy.Application.Tests.Analytics;

/// <summary>
/// Parity, untruncated paging, and PDF/XLSX/CSV rendering tests for
/// <see cref="AcademyOperationalReportDatasetProvider"/> and
/// <see cref="AcademyFeesReceivableReportDatasetProvider"/>.
/// </summary>
public sealed class AcademyReportingProvidersTests
{
    private sealed class InMemoryAcademyDbContext(
        DbContextOptions options,
        ICurrentUser currentUser
    ) : AcademyDbContext(options, new DatabaseOptions(), currentUser);

    [Fact]
    public async Task OperationalProvider_WithOver1000Enrollments_ExportsAllRowsViaAsNoTrackingBatchingAndRendersPdfXlsxCsv()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Username.Returns("academy.admin");
        user.IsSystemProtectedAdmin.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var dbOptions = new DbContextOptionsBuilder<InMemoryAcademyDbContext>()
            .UseInMemoryDatabase($"academy-op-1200-{Guid.NewGuid():N}")
            .Options;
        await using var db = new InMemoryAcademyDbContext(dbOptions, user);

        db.Programs.Add(
            new AcademyProgram
            {
                Id = programId,
                TenantId = tenantId,
                NameEn = "Elite Football",
                NameAr = "كرة القدم",
                Status = ProgramStatus.Published,
            }
        );
        db.Offerings.Add(
            new ProgramOffering
            {
                Id = offeringId,
                TenantId = tenantId,
                ProgramId = programId,
                BranchId = branchId,
                NameEn = "U14 Evening",
                MaxCapacity = 2000,
                Status = OfferingStatus.OpenForEnrollment,
            }
        );

        var enrollments = Enumerable
            .Range(0, 1_150)
            .Select(i => new AcademyEnrollment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AthleteId = athleteId,
                OfferingId = offeringId,
                EnrollmentDate = new DateOnly(2026, 10, 1),
                Status = EnrollmentStatus.Active,
                BillingStatus = BillingStatus.Invoiced,
                PriceAmount = 500m + i,
                PriceCurrency = "SAR",
                CreatedAt = DateTime.UtcNow.AddMinutes(-i),
            })
            .ToList();
        db.Enrollments.AddRange(enrollments);
        await db.SaveChangesAsync();

        var provider = new AcademyOperationalReportDatasetProvider(
            new AcademyRepository<AcademyEnrollment>(db),
            new AcademyRepository<ProgramOffering>(db),
            new AcademyRepository<AcademyProgram>(db),
            new AcademyRepository<AcademyAthlete>(db),
            new AcademyRepository<TrainingGroup>(db),
            new AcademyRepository<GroupMembership>(db),
            new AcademyRepository<AcademyTrial>(db),
            user,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption(),
            db
        );

        var renderer = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );
        var brand = DocumentBrandContext.CreateScripeDefault();

        foreach (
            var fmt in new[]
            {
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            }
        )
        {
            var dataset = await provider.BuildDatasetAsync(
                new ReportExecutionContext(
                    tenantId,
                    Guid.NewGuid(),
                    Filters: new Dictionary<string, string> { ["dataset"] = "enrollments" },
                    RequestedFormat: fmt
                ),
                CancellationToken.None
            );
            dataset.IsSuccess.Should().BeTrue();
            dataset.Value.Sections!.Single().Rows.Count.Should().Be(1_150);

            var file = await renderer.RenderReportAsync(
                dataset.Value,
                brand,
                fmt,
                CancellationToken.None
            );
            file.Content.Length.Should().BeGreaterThan(100);
        }
    }

    [Fact]
    public async Task FeesReceivableProvider_WithOver100Rows_PagesWithoutSilentTruncationAndIsolatesCurrencies()
    {
        var tenantId = Guid.NewGuid();
        var sender = Substitute.For<ISender>();
        var itemsPage1 = Enumerable
            .Range(0, 100)
            .Select(i => CreateFeeItem($"INV-1-{i:D3}", "SAR", 200m))
            .ToList();
        var itemsPage2 = Enumerable
            .Range(0, 35)
            .Select(i => CreateFeeItem($"INV-2-{i:D3}", "EGP", 300m))
            .ToList();

        var summaries = new List<AcademyFeesSummaryByCurrencyDto>
        {
            new("EGP", 10_500m, 0m, 10_500m, 0m, 35, 0, 35, 0, 0, 0),
            new("SAR", 20_000m, 0m, 20_000m, 0m, 100, 0, 100, 0, 0, 0),
        };

        sender
            .Send(
                Arg.Is<GetAcademyFeesReceivablesQuery>(q => q.Page == 1),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AcademyFeesReceivablesResponse(
                        itemsPage1,
                        summaries,
                        135,
                        1,
                        100,
                        DateTime.UtcNow,
                        []
                    )
                )
            );
        sender
            .Send(
                Arg.Is<GetAcademyFeesReceivablesQuery>(q => q.Page == 2),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new AcademyFeesReceivablesResponse(
                        itemsPage2,
                        summaries,
                        135,
                        2,
                        100,
                        DateTime.UtcNow,
                        []
                    )
                )
            );

        var user = Substitute.For<ICurrentUser>();
        user.Username.Returns("academy.finance");
        user.IsSystemProtectedAdmin.Returns(true);

        var provider = new AcademyFeesReceivableReportDatasetProvider(
            sender,
            user,
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        var dataset = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                tenantId,
                Guid.NewGuid(),
                RequestedFormat: CoreDocumentFormat.Xlsx
            ),
            CancellationToken.None
        );

        dataset.IsSuccess.Should().BeTrue();
        // Sections: [0] Currency Summary (2 buckets), [1] Detail Ledger (all 135 rows, no 100-row cap!)
        dataset.Value.Sections.Should().HaveCount(2);
        dataset.Value.Sections![0].Rows.Should().HaveCount(2);
        dataset.Value.Sections![1].Rows.Should().HaveCount(135);
    }

    [Theory]
    [InlineData("en", "Invoiced", "Outstanding", "Overdue")]
    [InlineData("ar", "إجمالي المفوتر", "المتبقي", "المتأخرات")]
    public async Task FeesReceivableProvider_WhenSummariesEmpty_RendersNeutralKpiLabelsAndDashWithoutFabricatingZeroOrCurrency(
        string locale,
        string expectedInvoicedLabel,
        string expectedOutstandingLabel,
        string expectedOverdueLabel
    )
    {
        var tenantId = Guid.NewGuid();
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AcademyFeesReceivablesResponse([], [], 0, 1, 100, DateTime.UtcNow, [])
                )
            );

        var user = Substitute.For<ICurrentUser>();
        user.Username.Returns("academy.finance");
        user.IsSystemProtectedAdmin.Returns(true);

        var provider = new AcademyFeesReceivableReportDatasetProvider(
            sender,
            user,
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            AcademyTestDoubles.PassthroughIdEncryption()
        );

        var dataset = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                tenantId,
                Guid.NewGuid(),
                Locale: locale,
                RequestedFormat: CoreDocumentFormat.Pdf
            ),
            CancellationToken.None
        );

        dataset.IsSuccess.Should().BeTrue();
        var kpis = dataset.Value.KpiCards;
        kpis.Should().NotBeNull();
        kpis!.Should().HaveCount(4);

        kpis[1].Label.Should().Be(expectedInvoicedLabel);
        kpis[1].Value.Should().Be("—");
        kpis[2].Label.Should().Be(expectedOutstandingLabel);
        kpis[2].Value.Should().Be("—");
        kpis[3].Label.Should().Be(expectedOverdueLabel);
        kpis[3].Value.Should().Be("—");

        foreach (var card in kpis)
        {
            card.Label.Should().NotContain("()");
            card.Label.Should().NotContain("SAR");
            card.Value.Should().NotContain("0.00");
            card.Value.Should().NotContain("SAR");
        }
    }

    private static AcademyFeeReceivableItemDto CreateFeeItem(
        string invoiceRef,
        string currency,
        decimal amount
    ) =>
        new(
            EnrollmentId: Guid.NewGuid(),
            AthleteId: Guid.NewGuid(),
            AthleteNameEn: "Test Athlete",
            AthleteNameAr: "رياضي",
            OfferingId: Guid.NewGuid(),
            OfferingNameEn: "Evening Offering",
            OfferingNameAr: "مسائي",
            ProgramId: Guid.NewGuid(),
            ProgramNameEn: "Football",
            BranchId: Guid.NewGuid(),
            EnrollmentDate: new DateOnly(2026, 10, 1),
            EnrollmentStatus: "Active",
            BillingStatus: "Invoiced",
            QuoteAmount: amount,
            PriceCurrency: currency,
            FinanceInvoiceReference: invoiceRef,
            FinanceInvoiceStatus: "Issued",
            TotalInvoicedAmount: amount,
            PaidAmount: 0m,
            OutstandingAmount: amount,
            IssuedAtUtc: DateTime.UtcNow,
            DueAtUtc: DateTime.UtcNow.AddDays(7),
            IsOverdue: false,
            DaysOverdue: 0,
            PayerPartyId: null,
            Notes: null,
            Allocations: [],
            ProgramNameAr: "كرة القدم"
        );
}
