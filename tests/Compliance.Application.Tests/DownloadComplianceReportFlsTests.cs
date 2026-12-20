using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Compliance.Application.Queries.Reports;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using DataTransfer.Application.Abstractions;
using DataTransfer.Infrastructure.Services;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies that <see cref="DownloadComplianceReportQueryHandler"/> enforces field-level
/// security (FLS) via <see cref="IRestrictedFieldsResolver"/> across genuine CSV (UTF-8 BOM),
/// JSON, XLSX (OpenXmlValidator-valid), and PDF (QuestPDF) downloads as well as export filenames.
/// </summary>
public sealed class DownloadComplianceReportFlsTests
{
    private static readonly Guid ReportId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ComplianceReport BuildReadyReport() =>
        new()
        {
            Id = ReportId,
            TenantId = TenantId,
            ReportType = "SecretAuditType",
            Title = "Confidential Q4 Audit",
            RegulationProfile = new RegulationProfile { Code = "GDPR-EU", Name = "GDPR" },
            PeriodStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            PeriodEnd = new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Utc),
            GeneratedAt = new DateTime(2026, 4, 1, 12, 0, 0, DateTimeKind.Utc),
            IsReady = true,
        };

    private static IDocumentGenerationService CreateDocumentGeneration(
        out List<ReportDocumentModel> capturedModels
    )
    {
        QuestPdfLicenseInitializer.Configure(new ConfigurationBuilder().Build());
        DocumentFontRegistry.EnsureInitialized();

        var models = new List<ReportDocumentModel>();
        capturedModels = models;

        var brandResolver = Substitute.For<IDocumentBrandContextResolver>();
        brandResolver
            .ResolveAsync(
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => DocumentBrandContext.CreateScripeDefault(ci.ArgAt<string?>(1) ?? "en"));

        var innerEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );
        var capturingEngine = new CapturingRenderEngine(innerEngine, models);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(false);

        return new TransactionalDocumentOrchestrator(
            brandResolver,
            capturingEngine,
            Substitute.For<IAuditService>(),
            currentUser,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );
    }

    private sealed class CapturingRenderEngine(
        IDocumentRenderEngine inner,
        List<ReportDocumentModel> captured
    ) : IDocumentRenderEngine
    {
        public Task<GeneratedDocumentFile> RenderReportAsync(
            ReportDocumentModel model,
            DocumentBrandContext brand,
            CoreDocumentFormat format,
            CancellationToken ct = default
        )
        {
            captured.Add(model);
            return inner.RenderReportAsync(model, brand, format, ct);
        }

        public Task<GeneratedDocumentFile> RenderTransactionalDocumentAsync(
            TransactionalDocumentModel model,
            DocumentBrandContext brand,
            CoreDocumentFormat format = CoreDocumentFormat.Pdf,
            CancellationToken ct = default
        ) => inner.RenderTransactionalDocumentAsync(model, brand, format, ct);

        public Task RenderStyledSpreadsheetAsync(
            Stream output,
            CoreDocumentFormat format,
            string sheetName,
            IReadOnlyList<Core.Application.DataExchange.DataExchangeColumnDescriptor> columns,
            IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
            DocumentBrandContext brand,
            string? entityKey = null,
            string? schemaFingerprint = null,
            IReadOnlyList<ReportKpiCard>? summaryKpis = null,
            CancellationToken ct = default
        ) =>
            inner.RenderStyledSpreadsheetAsync(
                output,
                format,
                sheetName,
                columns,
                rows,
                brand,
                entityKey,
                schemaFingerprint,
                summaryKpis,
                ct
            );
    }

    private static (
        DownloadComplianceReportQueryHandler Handler,
        IRestrictedFieldsResolver Resolver,
        List<ReportDocumentModel> CapturedModels
    ) CreateHandler(bool isSystemProtectedAdmin, params string[] restrictedFields)
    {
        var repo = Substitute.For<IComplianceReportRepository>();
        repo.GetByIdAsync(ReportId, Arg.Any<CancellationToken>()).Returns(BuildReadyReport());

        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        user.IsSuperAdmin.Returns(false);
        user.EffectiveTenantId.Returns(TenantId);
        user.TenantId.Returns(TenantId);
        user.HasPermission("compliance_reports.view").Returns(true);

        var checker = Substitute.For<IPermissionChecker>();
        checker.CanAccessTenantAsync(TenantId, Arg.Any<CancellationToken>()).Returns(true);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(TenantId).Returns("enc-tenant-secret-42");

        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync("compliance_reports", Arg.Any<CancellationToken>())
            .Returns(set);
        resolver
            .GetRestrictedFieldsAsync("compliance.reports", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var docGen = CreateDocumentGeneration(out var capturedModels);

        var handler = new DownloadComplianceReportQueryHandler(
            repo,
            user,
            checker,
            idEnc,
            resolver,
            docGen
        );
        return (handler, resolver, capturedModels);
    }

    [Theory]
    [InlineData("csv", ".csv", "text/csv")]
    [InlineData("json", ".json", "application/json")]
    [InlineData(
        "xlsx",
        ".xlsx",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    )]
    [InlineData("pdf", ".pdf", "application/pdf")]
    public async Task Handle_RedactsRestrictedFieldsAcrossAllFormatsAndFilename(
        string format,
        string expectedExt,
        string expectedMimePrefix
    )
    {
        var (handler, _, capturedModels) = CreateHandler(
            isSystemProtectedAdmin: false,
            "title",
            "regulation",
            "tenantId",
            "reportType",
            "periodStart"
        );

        var result = await handler.Handle(
            new DownloadComplianceReportQuery(ReportId, "enc-fallback", format),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FileName.Should().EndWith(expectedExt);
        result.Value.FileName.Should().NotContain("SecretAuditType");
        result.Value.ContentType.Should().Contain(expectedMimePrefix);

        if (format is "csv" or "json")
        {
            var body = Encoding.UTF8.GetString(result.Value.Content);
            body.Should().NotContain("Confidential Q4 Audit");
            body.Should().NotContain("GDPR-EU");
            body.Should().NotContain("enc-tenant-secret-42");
            body.Should().NotContain("SecretAuditType");
            body.Should().NotContain("2026-01-01");
            body.Should().Contain("2026-03-31");
        }
        else if (format == "xlsx")
        {
            using var ms = new MemoryStream(result.Value.Content);
            using var doc = SpreadsheetDocument.Open(ms, false);
            var errors = new OpenXmlValidator(FileFormatVersions.Microsoft365)
                .Validate(doc)
                .ToList();
            errors.Should().BeEmpty("exported compliance XLSX must pass OpenXmlValidator");

            var serializedModel = JsonSerializer.Serialize(capturedModels.Single());
            serializedModel.Should().NotContain("Confidential Q4 Audit");
            serializedModel.Should().NotContain("GDPR-EU");
            serializedModel.Should().NotContain("enc-tenant-secret-42");
            serializedModel.Should().NotContain("SecretAuditType");
            serializedModel.Should().NotContain("2026-01-01");
            serializedModel.Should().Contain("2026-03-31");
        }
        else if (format == "pdf")
        {
            Encoding.ASCII.GetString(result.Value.Content, 0, 7).Should().Be("%PDF-1.");
            result.Value.Content.Length.Should().BeGreaterThan(2000);

            var serializedModel = JsonSerializer.Serialize(capturedModels.Single());
            serializedModel.Should().Contain("[REDACTED]");
            serializedModel.Should().NotContain("Confidential Q4 Audit");
            serializedModel.Should().NotContain("GDPR-EU");
            serializedModel.Should().NotContain("enc-tenant-secret-42");
            serializedModel.Should().NotContain("SecretAuditType");
            serializedModel.Should().NotContain("2026-01-01");
            serializedModel.Should().Contain("2026-03-31");
        }
    }

    [Fact]
    public async Task Handle_JsonFormat_SetsRestrictedPropertiesToNull()
    {
        var (handler, _, _) = CreateHandler(isSystemProtectedAdmin: false, "title", "tenantId");

        var result = await handler.Handle(
            new DownloadComplianceReportQuery(ReportId, "enc-fallback", "json"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        using var doc = JsonDocument.Parse(result.Value.Content);
        doc.RootElement.GetProperty("title").ValueKind.Should().Be(JsonValueKind.Null);
        doc.RootElement.GetProperty("tenantId").ValueKind.Should().Be(JsonValueKind.Null);
        doc.RootElement.GetProperty("regulation").GetString().Should().Be("GDPR-EU");
    }

    [Fact]
    public async Task Handle_PdfFormat_RendersGenuineQuestPdfWithRedactedPlaceholderForRestrictedFields()
    {
        var (handler, _, capturedModels) = CreateHandler(
            isSystemProtectedAdmin: false,
            "title",
            "regulation"
        );

        var result = await handler.Handle(
            new DownloadComplianceReportQuery(ReportId, "enc-fallback", "pdf"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ContentType.Should().Be("application/pdf");
        result.Value.FileName.Should().EndWith(".pdf");
        Encoding.ASCII.GetString(result.Value.Content, 0, 7).Should().Be("%PDF-1.");

        var serialized = JsonSerializer.Serialize(capturedModels.Single());
        serialized.Should().Contain("[REDACTED]");
        serialized.Should().NotContain("Confidential Q4 Audit");
        serialized.Should().NotContain("GDPR-EU");
    }

    [Fact]
    public async Task Handle_SystemProtectedAdmin_ReceivesUnredactedReportData()
    {
        var (handler, resolver, _) = CreateHandler(
            isSystemProtectedAdmin: true,
            "title",
            "regulation",
            "tenantId",
            "reportType"
        );

        var result = await handler.Handle(
            new DownloadComplianceReportQuery(ReportId, "enc-fallback", "csv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Content.Take(3).Should().Equal([0xEF, 0xBB, 0xBF]);
        var csv = Encoding.UTF8.GetString(result.Value.Content, 3, result.Value.Content.Length - 3);
        csv.Should().Contain("Confidential Q4 Audit");
        csv.Should().Contain("GDPR-EU");
        csv.Should().Contain("enc-tenant-secret-42");
        csv.Should().Contain("SecretAuditType");
        await resolver
            .DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
