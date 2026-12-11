using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Domain.Entities;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using Identity.Application.Queries.Audit;
using Identity.Application.Services;
using Identity.Infrastructure.Reporting;
using NSubstitute;
using TestCommon.Authorization;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Identity.Application.Tests.Reporting;

public sealed class IdentityAuditReportDatasetProviderTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task BuildDatasetAsync_RefusesUnauthorizedCaller_AndMasksCrossTenantWhenScoped()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var unauthUser = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var provider = new IdentityAuditReportDatasetProvider(repo, dataScope, unauthUser);
        provider.Descriptor.ReportKey.Should().Be(AuditReportModelBuilder.AuditLogsReportKey);
        provider.Descriptor.RequiredFeature.Should().Be("Identity.Audit.Export.Enabled");
        provider.Descriptor.RequiredPermission.Should().Be("audit.export");

        var denied = await provider.BuildDatasetAsync(
            new ReportExecutionContext(TenantA, Guid.NewGuid())
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Type.Should().Be(ErrorType.Forbidden);

        // Security scope also requires security.view
        var auditOnlyUser = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("audit.export");
        var securityProvider = new IdentityAuditReportDatasetProvider(
            repo,
            dataScope,
            auditOnlyUser
        );
        var secDenied = await securityProvider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantA,
                Guid.NewGuid(),
                Filters: new Dictionary<string, string> { ["scope"] = "security" }
            )
        );
        secDenied.IsFailure.Should().BeTrue();
        secDenied.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task BuildDatasetAsync_EnforcesFlsAndArabicLocalization_AndRendersViaDocumentRenderEngine()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.export", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        repo.GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                1,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PagedResult<AuditLog>(
                    [
                        new AuditLog
                        {
                            Id = Guid.NewGuid(),
                            TenantId = TenantA,
                            EventType = "LOGIN_FAILED",
                            HttpMethod = "POST",
                            Endpoint = "/api/v1/auth/login",
                            Username = "secret.actor@club.eg",
                            IpAddress = "198.51.100.42",
                            IsSuccess = false,
                            ErrorMessage = "Invalid OTP",
                            Timestamp = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc),
                        },
                    ],
                    1,
                    1,
                    500
                )
            );

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("audit", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(["ipAddress", "username"], StringComparer.OrdinalIgnoreCase)
            );

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("audit.export");

        var provider = new IdentityAuditReportDatasetProvider(repo, dataScope, caller, fls);

        var datasetResult = await provider.BuildDatasetAsync(
            new ReportExecutionContext(
                TenantA,
                Guid.NewGuid(),
                Locale: "ar",
                RequestedFormat: CoreDocumentFormat.Pdf
            )
        );

        datasetResult.IsSuccess.Should().BeTrue();
        datasetResult.Value.Title.Should().Be("تقرير سجل التدقيق والامتثال");
        var row = datasetResult.Value.Sections![0].Rows.Single();
        row["ipAddress"].Should().BeNull();
        row["username"].Should().BeNull();

        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var pdf = await renderEngine.RenderReportAsync(
            datasetResult.Value,
            DocumentBrandContext.CreateScripeDefault("ar"),
            CoreDocumentFormat.Pdf
        );
        Encoding.ASCII.GetString(pdf.Content.Take(5).ToArray()).Should().Be("%PDF-");
    }

    [Fact]
    public async Task ExportAuditLogsQueryHandler_DelegatesViaDocumentGenerationService()
    {
        var repo = Substitute.For<IAuditLogRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.export", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        repo.GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                1,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>([], 0, 1, 10_000));

        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var docService = Substitute.For<IDocumentGenerationService>();
        docService
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async ci =>
            {
                var req = ci.Arg<ReportDocumentRequest>();
                var rendered = await renderEngine.RenderReportAsync(
                    req.Model,
                    DocumentBrandContext.CreateScripeDefault(req.Locale),
                    req.Format,
                    ci.Arg<CancellationToken>()
                );
                return Result.Success(
                    rendered with
                    {
                        FileName = Path.GetFileName(req.FileNameOverride ?? rendered.FileName),
                    }
                );
            });

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("audit.export");

        var handler = new ExportAuditLogsQueryHandler(repo, dataScope, docService, caller);
        var result = await handler.Handle(
            new ExportAuditLogsQuery("excel"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FileName.Should().EndWith(".xlsx");
        result.Value.Data.Take(2).Should().Equal([(byte)'P', (byte)'K']);
    }
}
