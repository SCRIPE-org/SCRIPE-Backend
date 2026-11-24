using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Compliance.Application.Queries.Reports;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// Verifies that <see cref="DownloadComplianceReportQueryHandler"/> enforces field-level
/// security (FLS) via <see cref="IRestrictedFieldsResolver"/> across CSV, JSON, TSV (XLSX),
/// and TXT (PDF) downloads as well as export filenames.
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

    private static (
        DownloadComplianceReportQueryHandler Handler,
        IRestrictedFieldsResolver Resolver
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

        var handler = new DownloadComplianceReportQueryHandler(
            repo,
            user,
            checker,
            idEnc,
            resolver
        );
        return (handler, resolver);
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("json")]
    [InlineData("xlsx")]
    [InlineData("pdf")]
    public async Task Handle_RedactsRestrictedFieldsAcrossAllFormatsAndFilename(string format)
    {
        var (handler, _) = CreateHandler(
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
        var body = Encoding.UTF8.GetString(result.Value.Content);
        body.Should().NotContain("Confidential Q4 Audit");
        body.Should().NotContain("GDPR-EU");
        body.Should().NotContain("enc-tenant-secret-42");
        body.Should().NotContain("SecretAuditType");
        body.Should().NotContain("2026-01-01");
        result.Value.FileName.Should().NotContain("SecretAuditType");
        // Non-restricted field remains intact
        body.Should().Contain("2026-03-31");
    }

    [Fact]
    public async Task Handle_JsonFormat_SetsRestrictedPropertiesToNull()
    {
        var (handler, _) = CreateHandler(isSystemProtectedAdmin: false, "title", "tenantId");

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
    public async Task Handle_PdfTextFormat_RendersRedactedPlaceholderForRestrictedFields()
    {
        var (handler, _) = CreateHandler(isSystemProtectedAdmin: false, "title", "regulation");

        var result = await handler.Handle(
            new DownloadComplianceReportQuery(ReportId, "enc-fallback", "pdf"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var text = Encoding.UTF8.GetString(result.Value.Content);
        text.Should().Contain("[REDACTED]");
        text.Should().NotContain("Confidential Q4 Audit");
        text.Should().NotContain("GDPR-EU");
    }

    [Fact]
    public async Task Handle_SystemProtectedAdmin_ReceivesUnredactedReportData()
    {
        var (handler, resolver) = CreateHandler(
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
        var csv = Encoding.UTF8.GetString(result.Value.Content);
        csv.Should().Contain("Confidential Q4 Audit");
        csv.Should().Contain("GDPR-EU");
        csv.Should().Contain("enc-tenant-secret-42");
        csv.Should().Contain("SecretAuditType");
        await resolver
            .DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
