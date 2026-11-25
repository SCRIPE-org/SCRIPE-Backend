using System.Reflection;
using System.Text;
using API.Controllers;
using API.Controllers.Plugins;
using API.Filters;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Features.Webhooks;
using Core.Application.Security;
using Core.Infrastructure.Services;
using Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace API.UnitTests.Security;

public sealed class ApiPaginationUploadAndOnboardingSecurityTests
{
    private sealed class PagingQueryRequest
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    [Fact]
    public void PaginationNormalizationFilter_ClampsTopLevelAndObjectArguments()
    {
        var filter = new PaginationNormalizationFilter();
        var dto = new PagingQueryRequest { Page = -3, PageSize = 5000 };
        var args = new Dictionary<string, object?>
        {
            ["page"] = 0,
            ["pageSize"] = 999,
            ["query"] = dto,
        };
        var actionCtx = new ActionContext(
            new DefaultHttpContext(),
            new RouteData(),
            new ActionDescriptor()
        );
        var executing = new ActionExecutingContext(
            actionCtx,
            Array.Empty<IFilterMetadata>(),
            args,
            new object()
        );

        filter.OnActionExecuting(executing);

        args["page"].Should().Be(1);
        args["pageSize"].Should().Be(100);
        dto.Page.Should().Be(1);
        dto.PageSize.Should().Be(100);
    }

    [Fact]
    public void MediaUploadSecurityPolicy_StripsInlineStyleSvg_AndValidatesVideoMagicBytes()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg">
              <rect width="20" height="20" style="background:url(https://evil.example/leak)" />
              <set attributeName="style" to="filter:url(#x)" />
            </svg>
            """;

        var sanitized = FileService.SanitizeSvgContent(svg);
        sanitized.Should().NotContain("style=");
        sanitized.Should().NotContain("<set");
        sanitized.Should().Contain("<rect width=\"20\" height=\"20\"");

        var validMp4 = new byte[] { 0, 0, 0, 0x18, 0x66, 0x74, 0x79, 0x70, 0x69, 0x73, 0x6F, 0x6D };
        var validMov = new byte[] { 0, 0, 0, 0x20, 0x6D, 0x6F, 0x6F, 0x76, 0, 0, 0, 0 };
        var validAvi = new byte[]
        {
            0x52, 0x49, 0x46, 0x46, 0x10, 0, 0, 0, 0x41, 0x56, 0x49, 0x20,
        };
        var spoofedExe = Encoding.ASCII.GetBytes("MZ\x90\x00ThisIsAnExecutableFile");

        using var mp4Stream = new MemoryStream(validMp4);
        using var movStream = new MemoryStream(validMov);
        using var aviStream = new MemoryStream(validAvi);
        using var spoofStream = new MemoryStream(spoofedExe);

        MediaUploadSecurityPolicy.ValidateMagicBytes(mp4Stream, "mp4").Should().BeTrue();
        mp4Stream.Position.Should().Be(0);
        MediaUploadSecurityPolicy.ValidateMagicBytes(movStream, ".mov").Should().BeTrue();
        MediaUploadSecurityPolicy.ValidateMagicBytes(aviStream, "avi").Should().BeTrue();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "mp4").Should().BeFalse();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "mov").Should().BeFalse();
        MediaUploadSecurityPolicy.ValidateMagicBytes(spoofStream, "avi").Should().BeFalse();
    }

    [Fact]
    public async Task OnboardingController_RequiresSignedSessionCookie_AndIsolatesSessionRef()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<GetOnboardingFlowQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OnboardingFlowDto(Array.Empty<OnboardingQuestionDto>())));
        mediator
            .Send(Arg.Any<SubmitOnboardingAnswerCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "test_onboarding_hmac_secret_at_least_32_bytes_long",
                }
            )
            .Build();

        var flowCtx = new DefaultHttpContext();
        var flowController = new OnboardingController(mediator, config)
        {
            ControllerContext = new ControllerContext { HttpContext = flowCtx },
        };

        await flowController.GetFlow(null);
        var setCookie = flowCtx.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scr_onboarding_sid=");
        setCookie.ToLowerInvariant().Should().Contain("httponly");

        var rawPair = setCookie.Split(';', 2)[0];
        var signedCookieValue = rawPair["scr_onboarding_sid=".Length..];

        var unauthenticatedAnswer = new OnboardingController(mediator, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var rejectedMissing = await unauthenticatedAnswer.SubmitAnswer(
            new SubmitAnswerRequest("session-12345678", "scale", "[\"medium\"]")
        );
        (rejectedMissing as ObjectResult)?.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        var tamperedCtx = new DefaultHttpContext();
        tamperedCtx.Request.Headers.Cookie = "scr_onboarding_sid=forged.9999999999.deadbeef";
        var rejectedTampered = new OnboardingController(mediator, config)
        {
            ControllerContext = new ControllerContext { HttpContext = tamperedCtx },
        };
        var tamperedRes = await rejectedTampered.SubmitAnswer(
            new SubmitAnswerRequest("session-12345678", "scale", "[\"medium\"]")
        );
        (tamperedRes as ObjectResult)?.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        var validCtx = new DefaultHttpContext();
        validCtx.Request.Headers.Cookie = $"scr_onboarding_sid={signedCookieValue}";
        var authedAnswer = new OnboardingController(mediator, config)
        {
            ControllerContext = new ControllerContext { HttpContext = validCtx },
        };
        var okRes = await authedAnswer.SubmitAnswer(
            new SubmitAnswerRequest("session-12345678", "scale", "[\"medium\"]")
        );
        okRes.Should().BeOfType<NoContentResult>();

        await mediator
            .Received(1)
            .Send(
                Arg.Is<SubmitOnboardingAnswerCommand>(c =>
                    c.SessionRef.EndsWith(":session-12345678", StringComparison.Ordinal)
                    && c.SessionRef.Length > "session-12345678".Length + 10
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("https://localhost./webhook", false)]
    [InlineData("https://sub.localhost/webhook", false)]
    [InlineData("https://metadata.google.internal./", false)]
    [InlineData("https://webhooks.partner.example/events", true)]
    public void WebhookUrlPolicy_HandlesTrailingDotsAndLocalhostSubdomains(
        string url,
        bool expected
    )
    {
        WebhookUrlPolicy.IsStructurallyValid(url).Should().Be(expected);
    }

    [Fact]
    public void HeavyUploadExportAndAuthControllers_EnforceExpectedRateLimitPolicies()
    {
        typeof(PluginAuthController)
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("Login");

        typeof(OnboardingController)
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("public-discovery");

        typeof(OnboardingController)
            .GetMethod(nameof(OnboardingController.SubmitAnswer))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("signup-status");

        typeof(AuditController)
            .GetMethod(nameof(AuditController.ExportLogs))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("export-heavy");

        typeof(DashboardController)
            .GetMethod(nameof(DashboardController.ExportOverview))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("export-heavy");

        typeof(PaymentGatewaySettingsController)
            .GetMethod(nameof(PaymentGatewaySettingsController.TestConnection))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("export-heavy");

        typeof(UploadsController)
            .GetMethod(nameof(UploadsController.UploadImage))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("mutation-api");

        typeof(EmailsController)
            .GetMethod(nameof(EmailsController.SendBulkEmail))!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("export-heavy");
    }
}
