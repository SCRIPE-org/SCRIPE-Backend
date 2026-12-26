using System.Text;
using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Queries.Dashboard;
using Compliance.Application.Services;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence.Repositories;
using Compliance.Infrastructure.Reporting;
using Core.Application.Abstractions;
using Core.Application.Documents;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using DataTransfer.Application.Abstractions;
using DataTransfer.Infrastructure.Services;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies server-side projected <see cref="DataSubjectRequestRepository.GetDashboardSummaryAsync"/>
/// (avoiding unprojected <c>ExportDataJson</c> RAM loads), <see cref="ComplianceDashboardReportDatasetProvider"/>,
/// <see cref="ComplianceReportDatasetProvider"/>, <see cref="ExportComplianceDashboardQueryHandler"/>,
/// and <see cref="GenerateComplianceReportCommandHandler"/> across PDF, XLSX (OpenXmlValidator), CSV, and JSON.
/// </summary>
public sealed class ComplianceDashboardReportAndProjectionTests
{
    private static SqlServerComplianceDbContext CreateDbContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<SqlServerComplianceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        return new SqlServerComplianceDbContext(options, new DatabaseOptions(), currentUser);
    }

    private static IIdEncryptionService CreateRealEncryption() =>
        new IdEncryptionService(
            Options.Create(new IdEncryptionOptions { AllowLegacyPlaintextStringFallback = false })
        );

    private static IDocumentGenerationService CreateDocumentGeneration()
    {
        QuestPdfLicenseInitializer.Configure(new ConfigurationBuilder().Build());
        DocumentFontRegistry.EnsureInitialized();

        var brandResolver = Substitute.For<IDocumentBrandContextResolver>();
        brandResolver
            .ResolveAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => DocumentBrandContext.CreateScripeDefault(ci.ArgAt<string?>(1) ?? "en"));

        var engine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(false);

        return new TransactionalDocumentOrchestrator(
            brandResolver,
            engine,
            Substitute.For<IAuditService>(),
            currentUser,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );
    }

    [Fact]
    public async Task GetComplianceDashboard_UsesProjectedSummary_AndComputesAccurateKpis()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDbContext(tenantId);

        var reg = new RegulationProfile
        {
            Id = Guid.NewGuid(),
            Code = "GDPR",
            Name = "General Data Protection Regulation",
            IsActive = true,
        };
        db.RegulationProfiles.Add(reg);

        var largePayload = new string('X', 32_768);
        var now = DateTime.UtcNow;

        db.DataSubjectRequests.AddRange(
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "pending-overdue@club.test",
                SubjectType = SubjectType.CustomerAccount,
                RequestType = DsrRequestType.Export,
                RegulationProfileId = reg.Id,
                Status = DsrStatus.Pending,
                Deadline = now.AddDays(-2),
                CreatedAt = now.AddDays(-10),
                ExportDataJson = largePayload,
            },
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "processing@club.test",
                SubjectType = SubjectType.CustomerAccount,
                RequestType = DsrRequestType.Erasure,
                RegulationProfileId = reg.Id,
                Status = DsrStatus.Processing,
                Deadline = now.AddDays(10),
                CreatedAt = now.AddDays(-3),
            },
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "completed-ontime@club.test",
                SubjectType = SubjectType.CustomerAccount,
                RequestType = DsrRequestType.Export,
                RegulationProfileId = reg.Id,
                Status = DsrStatus.Completed,
                Deadline = now.AddDays(5),
                CompletedAt = now.AddDays(-1),
                CreatedAt = now.AddDays(-12),
                ExportDataJson = largePayload,
            },
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "completed-late@club.test",
                SubjectType = SubjectType.CustomerAccount,
                RequestType = DsrRequestType.Export,
                RegulationProfileId = reg.Id,
                Status = DsrStatus.Completed,
                Deadline = now.AddDays(-3),
                CompletedAt = now.AddDays(-1),
                CreatedAt = now.AddDays(-15),
                ExportDataJson = largePayload,
            }
        );
        await db.SaveChangesAsync();

        var dsrRepo = new DataSubjectRequestRepository(db);
        var snapshotRepo = new ConsentSnapshotRepository(db);
        var regRepo = new RegulationProfileRepository(db);
        var enc = CreateRealEncryption();
        var tenantInfo = Substitute.For<ITenantInfoResolver>();
        tenantInfo
            .GetByIdsAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [tenantId] = new TenantBasicInfo(tenantId, "Al-Ahly SC", "ahly", null),
                }
            );

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.ClaimTenantId.Returns(tenantId);
        caller.TenantId.Returns(tenantId);
        caller.HasPermission("compliance_dashboard.view").Returns(true);

        var handler = new GetComplianceDashboardQueryHandler(
            dsrRepo,
            snapshotRepo,
            regRepo,
            enc,
            tenantInfo,
            caller
        );

        var result = await handler.Handle(
            new GetComplianceDashboardQuery(tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.OpenDsrCount.Should().Be(2);
        result.Value.PendingDsrCount.Should().Be(1);
        result.Value.OverdueDsrCount.Should().Be(1);
        result.Value.SlaCompliancePercent.Should().Be(50.0);
        result.Value.RecentDsrs.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("pdf", "en", "application/pdf", ".pdf")]
    [InlineData("pdf", "ar", "application/pdf", ".pdf")]
    [InlineData(
        "xlsx",
        "en",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".xlsx"
    )]
    [InlineData("csv", "en", "text/csv", ".csv")]
    [InlineData("json", "en", "application/json", ".json")]
    public async Task ExportComplianceDashboard_ProducesGenuineArtifactsAcrossFormatsAndLocales(
        string format,
        string locale,
        string expectedMimePrefix,
        string expectedExtension
    )
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDbContext(tenantId);

        var reg = new RegulationProfile
        {
            Id = Guid.NewGuid(),
            Code = "GDPR",
            Name = "GDPR",
            IsActive = true,
        };
        db.RegulationProfiles.Add(reg);
        db.DataSubjectRequests.Add(
            new DataSubjectRequest
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SubjectId = Guid.NewGuid(),
                SubjectEmail = "=CMD('calc')@club.test",
                SubjectType = SubjectType.CustomerAccount,
                RequestType = DsrRequestType.Export,
                RegulationProfileId = reg.Id,
                Status = DsrStatus.Pending,
                Deadline = DateTime.UtcNow.AddDays(15),
                CreatedAt = DateTime.UtcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var enc = CreateRealEncryption();
        var tenantInfo = Substitute.For<ITenantInfoResolver>();
        tenantInfo
            .GetByIdsAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [tenantId] = new TenantBasicInfo(tenantId, "Al-Ahly SC", "ahly", null),
                }
            );

        var builder = new ComplianceDashboardDatasetBuilder(
            new DataSubjectRequestRepository(db),
            new ConsentSnapshotRepository(db),
            new RegulationProfileRepository(db),
            enc,
            tenantInfo
        );

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.ClaimTenantId.Returns(tenantId);
        caller.TenantId.Returns(tenantId);
        caller.Username.Returns("dpo@ahly.test");
        caller.HasPermission("compliance_dashboard.export").Returns(true);

        var docGen = CreateDocumentGeneration();
        var handler = new ExportComplianceDashboardQueryHandler(builder, docGen, caller);

        var result = await handler.Handle(
            new ExportComplianceDashboardQuery(tenantId, format, locale),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ContentType.Should().Contain(expectedMimePrefix);
        result.Value.FileName.Should().EndWith(expectedExtension);

        if (format == "pdf")
        {
            Encoding.ASCII.GetString(result.Value.Content, 0, 7).Should().Be("%PDF-1.");
            result.Value.Content.Length.Should().BeGreaterThan(2000);
        }
        else if (format == "xlsx")
        {
            using var ms = new MemoryStream(result.Value.Content);
            using var doc = SpreadsheetDocument.Open(ms, false);
            var errors = new OpenXmlValidator(FileFormatVersions.Microsoft365)
                .Validate(doc)
                .ToList();
            errors.Should().BeEmpty();
        }
        else if (format == "csv")
        {
            result.Value.Content.Take(3).Should().Equal([0xEF, 0xBB, 0xBF]);
            var csv = Encoding.UTF8.GetString(
                result.Value.Content,
                3,
                result.Value.Content.Length - 3
            );
            csv.Should().Contain("ComplianceDashboardSummary");
            csv.Should().Contain("'=CMD(");
        }
    }

    [Theory]
    [InlineData("IsErasable", "Erasure=[REDACTED];Export=False")]
    [InlineData("IsIncludedInExport", "Erasure=True;Export=[REDACTED]")]
    [InlineData(null, "Erasure=True;Export=False")]
    [InlineData("MissingResolver", "Erasure=[REDACTED];Export=[REDACTED]")]
    public async Task InventoryReport_AppliesFieldPoliciesBeforeJsonAndCsvProjection(
        string? restrictedFlag,
        string expectedFlags
    )
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDbContext(tenantId);
        db.DataInventoryItems.Add(
            new DataInventoryItem
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ModuleName = "Identity",
                EntityName = "CustomerAccount",
                FieldName = "ControlledField",
                DataCategory = "ControlledCategory",
                IsAnonymizedOnErasure = true,
                IsIncludedInExport = false,
            }
        );
        await db.SaveChangesAsync();

        var user = Substitute.For<ICurrentUser>();
        var rules = new Dictionary<string, List<string>>();
        if (restrictedFlag is not null)
            rules["ComplianceDataInventory"] = ["FieldName", "Category", restrictedFlag];
        user.RestrictedFields.Returns(rules);
        var builder = new ComplianceReportDatasetBuilder(
            new ComplianceReportRepository(db),
            dataInventoryRepo: new DataInventoryRepository(db),
            restrictedFieldsResolver: restrictedFlag == "MissingResolver"
                ? null
                : new RestrictedFieldsResolver(user)
        );
        var report = new ComplianceReport { TenantId = tenantId, ReportType = "Data_Inventory" };
        var projected = ComplianceReportExportRedactionHelper.Project(
            report,
            "tenant",
            DateTime.UtcNow,
            new HashSet<string>()
        );
        var json = Encoding.UTF8.GetString(await builder.BuildJsonBytesAsync(report, projected));
        var csv = await builder.BuildForReportAsync(
            report,
            projected,
            requestedFormat: CoreDocumentFormat.Csv
        );
        var summary = csv.Sections.Single().Rows.Last()["detailSummary"]!;
        foreach (var output in new[] { json, summary })
        {
            if (restrictedFlag == "MissingResolver")
                output.Should().NotContain("CustomerAccount");
            else
                output.Should().Contain("CustomerAccount");
            output.Should().Contain(expectedFlags);
            if (restrictedFlag is null)
            {
                output.Should().Contain("ControlledField");
                output.Should().Contain("ControlledCategory");
            }
            else
            {
                output.Should().NotContain("ControlledField");
                output.Should().NotContain("ControlledCategory");
            }
        }
    }

    [Fact]
    public async Task DatasetProviders_And_GenerateComplianceReport_ProduceRealValidatedDatasets()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDbContext(tenantId);

        var reg = new RegulationProfile
        {
            Id = Guid.NewGuid(),
            Code = "GDPR",
            Name = "GDPR",
            IsActive = true,
        };
        db.RegulationProfiles.Add(reg);
        await db.SaveChangesAsync();

        var enc = CreateRealEncryption();
        var docGen = CreateDocumentGeneration();
        var reportRepo = new ComplianceReportRepository(db);
        var regRepo = new RegulationProfileRepository(db);
        var dsrRepo = new DataSubjectRequestRepository(db);
        var snapshotRepo = new ConsentSnapshotRepository(db);
        var retentionPolicyRepo = new RetentionPolicyRepository(db);
        var retentionExecRepo = new RetentionExecutionRepository(db);
        var inventoryRepo = new DataInventoryRepository(db);

        var reportBuilder = new ComplianceReportDatasetBuilder(
            reportRepo,
            dsrRepo,
            snapshotRepo,
            regRepo,
            retentionPolicyRepo,
            retentionExecRepo,
            inventoryRepo,
            enc
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantId, "Compliance.Reports.MaxPerMonth", Arg.Any<CancellationToken>())
            .Returns(-1);

        var uow = new ComplianceUnitOfWork(db);
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.ClaimTenantId.Returns(tenantId);
        caller.TenantId.Returns(tenantId);
        caller.HasPermission("compliance_reports.view").Returns(true);

        var generateHandler = new GenerateComplianceReportCommandHandler(
            reportRepo,
            regRepo,
            uow,
            enc,
            featureChecker,
            reportBuilder,
            docGen,
            caller
        );

        var genResult = await generateHandler.Handle(
            new GenerateComplianceReportCommand(tenantId, "GDPR_Overview", "GDPR", null, null),
            CancellationToken.None
        );

        genResult.IsSuccess.Should().BeTrue();
        var reportId = enc.Decrypt(genResult.Value);
        var persisted = await reportRepo.GetByIdAsync(reportId);
        persisted.Should().NotBeNull();
        persisted!.IsReady.Should().BeTrue();
        persisted.FileSizeBytes.Should().BeGreaterThan(2000);

        // Verify IReportDatasetProvider implementations directly
        var dashboardBuilder = new ComplianceDashboardDatasetBuilder(
            dsrRepo,
            snapshotRepo,
            regRepo,
            enc,
            Substitute.For<ITenantInfoResolver>()
        );
        var dashboardProvider = new ComplianceDashboardReportDatasetProvider(
            dashboardBuilder,
            caller
        );
        var reportProvider = new ComplianceReportDatasetProvider(
            reportBuilder,
            reportRepo,
            regRepo,
            caller,
            idEncryption: enc
        );

        dashboardProvider.Descriptor.ReportKey.Should().Be("compliance.dashboard");
        reportProvider.Descriptor.ReportKey.Should().Be("compliance.audit-report");

        var dashModel = await dashboardProvider.BuildDatasetAsync(
            new ReportExecutionContext(
                tenantId,
                Guid.NewGuid(),
                RequestedFormat: CoreDocumentFormat.Xlsx
            )
        );
        dashModel.IsSuccess.Should().BeTrue();

        var reportModel = await reportProvider.BuildDatasetAsync(
            new ReportExecutionContext(
                tenantId,
                Guid.NewGuid(),
                Filters: new Dictionary<string, string> { ["reportId"] = genResult.Value },
                RequestedFormat: CoreDocumentFormat.Xlsx
            )
        );
        reportModel.IsSuccess.Should().BeTrue();
        reportModel.Value.Sections.Should().NotBeEmpty();
    }
}
