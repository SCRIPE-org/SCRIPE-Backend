using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using API.Controllers.DataTransfer;
using API.Filters;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.Architecture;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using DataTransfer.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Unit tests verifying <see cref="ReportsController"/> authorization attributes, rate-limiting,
/// cache headers, FLS self-enforcement flags, synchronous file downloads, and 202 Accepted async queueing.
/// </summary>
public sealed class ReportsControllerTests
{
    [Fact]
    public void ReportsController_ShouldDeclareRequiredSecurityRateLimitingAndCacheAttributes()
    {
        var type = typeof(ReportsController);

        var moduleAttr = type.GetCustomAttribute<BelongsToModuleAttribute>();
        moduleAttr.Should().NotBeNull();
        moduleAttr!.ModuleName.Should().Be("DataTransfer");

        var resourceAttr = type.GetCustomAttribute<ResourceAttribute>();
        resourceAttr.Should().NotBeNull();
        resourceAttr!.ResourceName.Should().Be("datatransfer");

        type.GetCustomAttributes<AuthorizeAttribute>(inherit: false).Should().NotBeEmpty();
        type.GetCustomAttribute<OperationalUserOnlyAttribute>(inherit: false).Should().NotBeNull();

        var rateLimit = type.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimit.Should().NotBeNull();
        rateLimit!.PolicyName.Should().Be("export-heavy");

        var responseCache = type.GetCustomAttribute<ResponseCacheAttribute>();
        responseCache.Should().NotBeNull();
        responseCache!.NoStore.Should().BeTrue();
        responseCache.Location.Should().Be(ResponseCacheLocation.None);

        typeof(ReportsController)
            .GetMethod(nameof(ReportsController.GetCatalog))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("datatransfer.jobs.view");
        typeof(ReportsController)
            .GetMethod(nameof(ReportsController.Generate))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("datatransfer.jobs.manage");
        typeof(ReportsController)
            .GetMethod(nameof(ReportsController.DownloadReportJob))!
            .GetCustomAttribute<PermissionRequiredAttribute>()!
            .Permission.Should()
            .Be("datatransfer.jobs.view");
    }

    [Fact]
    public async Task GetCatalog_ShouldDispatchGetReportCatalogQueryAndReturnOk()
    {
        var mediator = Substitute.For<ISender>();
        IReadOnlyList<ReportCatalogItemDto> expected =
        [
            new(
                ReportKey: "finance.revenue-summary",
                OwningModule: "Finance",
                TitleEn: "Revenue Summary",
                TitleAr: "ملخص الإيرادات",
                DescriptionEn: "Monthly revenue",
                DescriptionAr: "الإيرادات الشهرية",
                ArtifactClass: DocumentArtifactClass.ExecutiveReport,
                SupportedFormats:
                [
                    Core.Application.Documents.DocumentFormat.Pdf,
                    Core.Application.Documents.DocumentFormat.Xlsx,
                ],
                DefaultOrientation: DocumentOrientation.Portrait,
                EstimatedMaxSyncRows: 500,
                IsFeatureEnabled: true,
                CanGenerate: true
            ),
        ];

        mediator
            .Send(Arg.Any<GetReportCatalogQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(expected));

        var controller = new ReportsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.GetCatalog();

        var ok = result.Should().BeOfType<OkObjectResult>();
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Generate_WhenSynchronous_ReturnsFileWithNosniffAndSelfEnforcedFlsFlag()
    {
        var mediator = Substitute.For<ISender>();
        var pdfBytes = "%PDF-1.4\n"u8.ToArray();
        var file = new GeneratedDocumentFile(pdfBytes, "application/pdf", "revenue-summary.pdf");

        mediator
            .Send(Arg.Any<GenerateReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new GenerateReportResultDto(ExecutedSynchronously: true, File: file))
            );

        var httpContext = new DefaultHttpContext();
        var controller = new ReportsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await controller.Generate(
            new GenerateReportRequestDto(
                "finance.revenue-summary",
                Core.Application.Documents.DocumentFormat.Pdf
            )
        );

        var fileResult = result.Should().BeOfType<FileContentResult>();
        fileResult.FileContents.Should().Equal(pdfBytes);
        fileResult.ContentType.Should().Be("application/pdf");
        fileResult.FileDownloadName.Should().Be("revenue-summary.pdf");
        httpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
        httpContext.Response.Headers.XContentTypeOptions.ToString().Should().Be("nosniff");
    }

    [Fact]
    public async Task Generate_WhenQueued_Returns202AcceptedWithJobDto()
    {
        var mediator = Substitute.For<ISender>();
        var jobDto = new DataTransferJobDto
        {
            Id = Guid.NewGuid(),
            Kind = DataTransferJobKind.Export,
            EntityKey = "finance.revenue-summary",
            ImportMode = "Report",
            FileFormat = "pdf",
            Status = DataTransferJobStatus.Queued,
        };

        mediator
            .Send(Arg.Any<GenerateReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new GenerateReportResultDto(ExecutedSynchronously: false, QueuedJob: jobDto)
                )
            );

        var controller = new ReportsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var result = await controller.Generate(
            new GenerateReportRequestDto(
                "finance.revenue-summary",
                Core.Application.Documents.DocumentFormat.Pdf,
                RunInBackground: true
            )
        );

        var accepted = result.Should().BeOfType<AcceptedResult>();
        accepted.Value.Should().Be(jobDto);
    }

    [Fact]
    public async Task DownloadReportJob_WhenAvailable_StreamsFileWithNosniffAndSelfEnforcedFlsFlag()
    {
        var mediator = Substitute.For<ISender>();
        var jobId = Guid.NewGuid();
        var payload = "col1,col2\n1,2\n"u8.ToArray();
        await using var stream = new MemoryStream(payload);

        mediator
            .Send(
                Arg.Is<DownloadReportJobQuery>(q => q.JobId == jobId),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new DataExchangeStreamFile(stream, "text/csv; charset=utf-8", "report.csv")
                )
            );

        var httpContext = new DefaultHttpContext();
        var controller = new ReportsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await controller.DownloadReportJob(jobId);

        var streamResult = result.Should().BeOfType<FileStreamResult>();
        streamResult.ContentType.Should().Be("text/csv; charset=utf-8");
        streamResult.FileDownloadName.Should().Be("report.csv");
        httpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
        httpContext.Response.Headers.XContentTypeOptions.ToString().Should().Be("nosniff");
    }

    [Fact]
    public void GenerateReportRequestDto_DeserializesFrontendCamelCasePayloadAndScalarFilters()
    {
        const string json = """
            {
              "reportKey": "finance.revenue-summary",
              "format": "pdf",
              "locale": "ar",
              "orientation": "landscape",
              "dateFrom": "2026-01-01T00:00:00Z",
              "dateTo": "2026-01-31T23:59:59Z",
              "search": "ahly",
              "filenamePrefix": "revenue",
              "filters": {
                "branchId": 42,
                "includeTax": true,
                "status": "Paid",
                "ignored": null
              }
            }
            """;

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

        var dto = JsonSerializer.Deserialize<GenerateReportRequestDto>(json, jsonOptions);

        dto.Should().NotBeNull();
        dto!.ReportKey.Should().Be("finance.revenue-summary");
        dto.Format.Should().Be(Core.Application.Documents.DocumentFormat.Pdf);
        dto.Locale.Should().Be("ar");
        dto.Orientation.Should().Be(DocumentOrientation.Landscape);
        dto.DateFrom.Should().Be(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        dto.DateTo.Should().Be(new DateTime(2026, 1, 31, 23, 59, 59, DateTimeKind.Utc));
        dto.FilenamePrefix.Should().Be("revenue");
        dto.Filters.Should().NotBeNull();
        dto.Filters!["branchId"].Should().Be("42");
        dto.Filters["includeTax"].Should().Be("true");
        dto.Filters["status"].Should().Be("Paid");
        dto.Filters.ContainsKey("ignored").Should().BeFalse();
    }
}
