using System.Reflection;
using API.Controllers;
using Microsoft.AspNetCore.RateLimiting;

namespace API.UnitTests.Security;

public sealed class UserPasswordResetOtpRateLimitTests
{
    [Fact]
    public void UserResetPassword_UsesPasswordResetRateLimit()
    {
        var method = typeof(UserAuthController).GetMethod(nameof(UserAuthController.ResetPassword));

        var limit = method?.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(limit);
        Assert.Equal("password-reset", limit.PolicyName);
    }
}
