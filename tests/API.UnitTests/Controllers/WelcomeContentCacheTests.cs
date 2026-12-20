using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCaching;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class WelcomeContentCacheTests
{
    [Theory]
    [InlineData("ar", false)]
    [InlineData("en", false)]
    [InlineData("ar", true)]
    [InlineData("en", true)]
    public async Task WelcomeContent_CachesOnlyWhenHostEnablesCaching(string lang, bool anonymous)
    {
        var sender = Substitute.For<ISender>();
        Result<SignupWelcomeContentDto> content = new SignupWelcomeContentDto(
            "Welcome",
            "Intro",
            "Start",
            0,
            "Trusted",
            [],
            []
        );
        sender
            .Send(new GetSignupWelcomeContentQuery(lang), CancellationToken.None)
            .Returns(content);
        var context = new DefaultHttpContext();
        var feature = Substitute.For<IResponseCachingFeature>();
        if (anonymous)
            context.Features.Set(feature);
        else
            context.Request.Headers.Cookie = $"scr_lang={lang}";

        var controller = new OnboardingController(sender)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
        var response = await controller.GetWelcomeContent(lang);
        Assert.IsType<OkObjectResult>(response);
        var headers = context.Response.Headers;
        if (anonymous)
        {
            Assert.Equal("lang", Assert.Single(feature.VaryByQueryKeys!));
            Assert.Equal("Accept-Language", headers.Vary.ToString());
            Assert.Equal("public,max-age=300", headers.CacheControl.ToString());
        }
        else
        {
            Assert.Equal("no-store", headers.CacheControl.ToString());
        }
    }
}
