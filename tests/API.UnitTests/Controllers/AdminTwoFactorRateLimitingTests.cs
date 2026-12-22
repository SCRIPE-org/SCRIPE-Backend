using System.Reflection;
using API.Controllers;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies brute-force rate limiting (<c>[EnableRateLimiting("Login")]</c>) is enforced on all
/// administrator 2FA setup, confirmation, disable, verify, and backup-code endpoints (<c>MFA-03</c>).
/// </summary>
public sealed class AdminTwoFactorRateLimitingTests
{
    [Theory]
    [InlineData(nameof(UserAuthController.Enable2FA))]
    [InlineData(nameof(UserAuthController.Confirm2FA))]
    [InlineData(nameof(UserAuthController.Verify2FA))]
    [InlineData(nameof(UserAuthController.Disable2FA))]
    [InlineData(nameof(UserAuthController.RegenerateBackupCodes))]
    public void TwoFactorEndpoints_ShouldDeclareLoginRateLimitingPolicy(string actionName)
    {
        var method = typeof(UserAuthController).GetMethod(actionName);
        method.Should().NotBeNull();

        var attr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        attr.Should().NotBeNull();
        attr!.PolicyName.Should().Be("Login");
    }
}
