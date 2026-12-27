using System.Security.Claims;
using System.Text.Json;
using API.Middleware;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Http;
using Xunit;
using TestCommon.Authorization;

namespace API.UnitTests.Middleware;

/// <summary>
/// Verifies <see cref="RequireMfaEnrollmentMiddleware"/> allows read-only bootstrap access to
/// <c>/account/context</c> while denying mutations and general API routes with <c>MFA_ENROLLMENT_REQUIRED</c>.
/// </summary>
public sealed class RequireMfaEnrollmentMiddlewareTests
{
    private static DefaultHttpContext CreateContext(string method, string path, bool requireEnroll)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        var claims = requireEnroll ? new[] { new Claim("mfa_enroll", "true") } : [];
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(claims, authenticationType: "TestJwt")
        );
        return context;
    }

    [Theory]
    [InlineData("GET", "/api/v1/account/context")]
    [InlineData("GET", "/api/account/context")]
    [InlineData("HEAD", "/api/v1/account/context")]
    [InlineData("GET", "/api/v1/account/security")]
    [InlineData("GET", "/api/v1/auth/user/principal")]
    [InlineData("GET", "/api/v1/customer-accounts/current")]
    [InlineData("GET", "/api/customer-accounts/current")]
    [InlineData("HEAD", "/api/v1/customer-accounts/current")]
    [InlineData("GET", "/api/v1/auth/user/2fa/status")]
    [InlineData("GET", "/api/v1/auth/user/password-policy")]
    [InlineData("GET", "/api/v1/auth/customer-account/password-policy")]
    [InlineData("GET", "/api/auth/customer-account/password-policy")]
    [InlineData("POST", "/api/v1/auth/user/refresh")]
    [InlineData("POST", "/api/v1/auth/user/logout")]
    [InlineData("POST", "/api/v1/auth/user/revoke")]
    [InlineData("POST", "/api/v1/auth/user/2fa/enable")]
    [InlineData("POST", "/api/v1/auth/user/2fa/confirm")]
    [InlineData("POST", "/api/v1/auth/customer-account/refresh")]
    [InlineData("POST", "/api/auth/customer-account/refresh")]
    [InlineData("POST", "/api/v1/auth/customer-account/logout")]
    [InlineData("POST", "/api/auth/customer-account/logout")]
    [InlineData("POST", "/api/v1/auth/customer-account/2fa/enable")]
    [InlineData("POST", "/api/v1/auth/customer-account/2fa/confirm")]
    public async Task InvokeAsync_WithMfaEnrollmentRequired_AllowsReadOnlyBootstrapRoutes(
        string method,
        string path
    )
    {
        var reachedNext = false;
        var middleware = new RequireMfaEnrollmentMiddleware(_ =>
        {
            reachedNext = true;
            return Task.CompletedTask;
        });

        var context = CreateContext(method, path, requireEnroll: true);
        await middleware.InvokeAsync(context);

        reachedNext.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Theory]
    [InlineData("POST", "/api/v1/account/context")]
    [InlineData("PUT", "/api/v1/account/security")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("PUT", "/api/v1/customer-accounts/current")]
    [InlineData("DELETE", "/api/v1/customer-accounts/current")]
    [InlineData("POST", "/api/v1/auth/customer-account/password-policy")]
    [InlineData("POST", "/api/v1/auth/customer-account/revoke")]
    [InlineData("GET", "/api/v1/auth/customer-account/principal")]
    [InlineData("GET", "/api/v1/auth/customer-account/2fa/status")]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/refresh")]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/logout")]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/revoke")]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/2fa/enable")]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/2fa/confirm")]
    [InlineData("GET", RetiredIdentityContract.AuthPath + "/principal")]
    [InlineData("GET", RetiredIdentityContract.AuthPath + "/2fa/status")]
    [InlineData("GET", RetiredIdentityContract.AuthPath + "/password-policy")]
    [InlineData("POST", "/api/v1/auth/user-retired/refresh")]
    [InlineData("POST", "/api/v1/auth/user-retired/logout")]
    [InlineData("POST", "/api/v1/auth/user-retired/revoke")]
    [InlineData("POST", "/api/v1/auth/user-retired/2fa/enable")]
    [InlineData("POST", "/api/v1/auth/user-retired/2fa/confirm")]
    [InlineData("GET", "/api/v1/auth/user-retired/principal")]
    [InlineData("GET", "/api/v1/auth/user-retired/2fa/status")]
    [InlineData("GET", "/api/v1/auth/user-retired/password-policy")]
    public async Task InvokeAsync_WithMfaEnrollmentRequired_BlocksMutationsAndNonBootstrapRoutes(
        string method,
        string path
    )
    {
        var reachedNext = false;
        var middleware = new RequireMfaEnrollmentMiddleware(_ =>
        {
            reachedNext = true;
            return Task.CompletedTask;
        });

        var context = CreateContext(method, path, requireEnroll: true);
        await middleware.InvokeAsync(context);

        reachedNext.Should().BeFalse();
        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        using var doc = JsonDocument.Parse(await reader.ReadToEndAsync());
        doc.RootElement.GetProperty("errorCode").GetString().Should().Be("MFA_ENROLLMENT_REQUIRED");
    }
}
