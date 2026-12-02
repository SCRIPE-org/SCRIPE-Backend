using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Reports;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.DTOs;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CustomFields.Application.Tests.Middleware;

/// <summary>
/// Verifies that all graduated binary export and PDF controller endpoints set
/// <see cref="FieldLevelSecurityKeys.SelfEnforced"/> on <see cref="HttpContext.Items"/>
/// on success, leave it unset on failure, and bypass static blob redirects when FLS applies.
/// </summary>
public sealed class BinaryExportSelfEnforcedControllerTests
{
    private static ControllerContext NewControllerContext() =>
        new() { HttpContext = new DefaultHttpContext() };

    [Fact]
    public async Task ComplianceReports_DownloadReport_SetsSelfEnforcedAndBypassesStaticRedirectWhenRestricted()
    {
        var reportId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetComplianceReportByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ComplianceReportResponse(
                        "enc-report",
                        "DSR",
                        "Q4",
                        "GDPR",
                        null,
                        null,
                        "/storage/reports/static.pdf",
                        128,
                        true,
                        DateTime.UtcNow,
                        "Club"
                    )
                )
            );
        mediator
            .Send(Arg.Any<DownloadComplianceReportQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ReportFileDownload([1, 2, 3], "text/csv", "compliance-report.csv")
                )
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["compliance_reports"] = ["title"] }
        );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-report").Returns(reportId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc-tenant");

        var controller = new ComplianceReportsController(mediator, currentUser, idEnc)
        {
            ControllerContext = NewControllerContext(),
        };

        var actionResult = await controller.DownloadReport("enc-report", "csv");

        actionResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }

    [Fact]
    public async Task ComplianceReports_DownloadReport_RedirectsToSafeLocalBlobWhenUnrestricted()
    {
        var reportId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetComplianceReportByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ComplianceReportResponse(
                        "enc-report",
                        "DSR",
                        "Q4",
                        "GDPR",
                        null,
                        null,
                        "/storage/reports/static.pdf",
                        128,
                        true,
                        DateTime.UtcNow,
                        "Club"
                    )
                )
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-report").Returns(reportId);

        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.IsLocalUrl("/storage/reports/static.pdf").Returns(true);

        var controller = new ComplianceReportsController(mediator, currentUser, idEnc)
        {
            ControllerContext = NewControllerContext(),
            Url = urlHelper,
        };

        var actionResult = await controller.DownloadReport("enc-report", "csv");

        actionResult.Should().BeOfType<RedirectResult>();
        controller
            .HttpContext.Items.ContainsKey(FieldLevelSecurityKeys.SelfEnforced)
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task AnalyticsController_ExportAndGenerateReport_SetSelfEnforcedOnSuccess()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<ExportAnalyticsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new byte[] { 1, 2, 3 }));
        mediator
            .Send(Arg.Any<GenerateAnalyticsReportCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new byte[] { 4, 5, 6 }));

        var idEnc = Substitute.For<IIdEncryptionService>();
        var controller = new AnalyticsController(mediator, idEnc)
        {
            ControllerContext = NewControllerContext(),
        };

        var exportResult = await controller.Export(
            new ExportAnalyticsRequest("csv", null, null, null, true, false, false, false)
        );
        exportResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);

        controller.ControllerContext = NewControllerContext();
        var reportResult = await controller.GenerateReport(
            new GenerateAnalyticsReportRequest(null, null, null, "USD")
        );
        reportResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }

    [Fact]
    public async Task InvoicesController_DownloadPdf_SetsSelfEnforcedOnSuccessAndLeavesUnsetOnFailure()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetInvoicePdfQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success("%PDF-1.4"u8.ToArray()));

        var controller = new InvoicesController(mediator)
        {
            ControllerContext = NewControllerContext(),
        };

        var okResult = await controller.DownloadPdf("enc-inv");
        okResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);

        mediator
            .Send(Arg.Any<GetInvoicePdfQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<byte[]>(Error.NotFound("Invoice not found.")));
        controller.ControllerContext = NewControllerContext();

        var errResult = await controller.DownloadPdf("enc-inv");
        errResult.Should().BeOfType<ObjectResult>();
        controller
            .HttpContext.Items.ContainsKey(FieldLevelSecurityKeys.SelfEnforced)
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task SubscriptionsController_ExportAndReceipt_SetSelfEnforcedOnSuccess()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<ExportSubscriptionsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ExportResult([1, 2], "text/csv", "subs.csv")));
        mediator
            .Send(Arg.Any<GenerateSubscriptionReceiptQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ExportResult([3, 4], "application/pdf", "receipt.pdf")));

        var controller = new SubscriptionsController(mediator, Substitute.For<ILocalizer>())
        {
            ControllerContext = NewControllerContext(),
        };

        var exportResult = await controller.ExportSubscriptions("csv");
        exportResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);

        controller.ControllerContext = NewControllerContext();
        var receiptResult = await controller.GetSubscriptionReceipt("enc-tenant");
        receiptResult.Should().BeOfType<FileContentResult>();
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }
}
