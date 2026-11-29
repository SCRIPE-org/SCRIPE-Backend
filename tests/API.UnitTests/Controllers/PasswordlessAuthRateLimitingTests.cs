using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies rate-limiting policy and authorization attributes on all passwordless
/// authentication endpoints (Magic Link, Phone OTP, QR Login).
/// </summary>
public sealed class PasswordlessAuthRateLimitingTests
{
    [Theory]
    [InlineData(
        typeof(MagicLinkController),
        nameof(MagicLinkController.RequestMagicLink),
        "password-reset",
        true
    )]
    [InlineData(
        typeof(MagicLinkController),
        nameof(MagicLinkController.VerifyMagicLink),
        "Login",
        true
    )]
    [InlineData(
        typeof(PhoneOtpLoginController),
        nameof(PhoneOtpLoginController.RequestOtp),
        "phone-otp-send",
        true
    )]
    [InlineData(
        typeof(PhoneOtpLoginController),
        nameof(PhoneOtpLoginController.VerifyOtp),
        "Login",
        true
    )]
    [InlineData(typeof(QrLoginController), nameof(QrLoginController.CreateSession), "Login", true)]
    [InlineData(typeof(QrLoginController), nameof(QrLoginController.CheckStatus), "qr-poll", true)]
    [InlineData(
        typeof(QrLoginController),
        nameof(QrLoginController.ApproveSession),
        "per-user",
        false
    )]
    [InlineData(
        typeof(QrLoginController),
        nameof(QrLoginController.RejectSession),
        "per-user",
        false
    )]
    public void PasswordlessEndpoint_ShouldDeclareExpectedRateLimitAndAuthAttributes(
        Type controllerType,
        string actionName,
        string expectedPolicy,
        bool expectAnonymous
    )
    {
        var method = controllerType.GetMethod(actionName)!;
        method.Should().NotBeNull();

        var rateLimit = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimit.Should().NotBeNull();
        rateLimit!.PolicyName.Should().Be(expectedPolicy);

        if (expectAnonymous)
        {
            method.GetCustomAttribute<AllowAnonymousAttribute>().Should().NotBeNull();
            method.GetCustomAttribute<AuthorizeAttribute>().Should().BeNull();
        }
        else
        {
            method.GetCustomAttribute<AuthorizeAttribute>().Should().NotBeNull();
            method.GetCustomAttribute<AllowAnonymousAttribute>().Should().BeNull();
        }
    }
}
