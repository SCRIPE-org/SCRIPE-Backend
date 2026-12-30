using System.Security.Claims;
using System.Text.Json;
using API.Middleware;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Http;
using TestCommon.Authorization;
using Xunit;

namespace API.UnitTests.Middleware;

public sealed class MustChangePasswordMiddlewareTests
{
    private static DefaultHttpContext CreateContext(
        string method,
        string path,
        params Claim[] claims
    )
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(claims, authenticationType: "TestJwt")
        );
        return context;
    }

    [Theory]
    [InlineData("POST", "/api/v1/auth/user/force-change-password")]
    [InlineData("POST", "/api/auth/user/force-change-password")]
    [InlineData("GET", "/api/v1/auth/user/principal")]
    [InlineData("POST", "/api/v1/auth/user/logout")]
    [InlineData("POST", "/api/v1/auth/user/refresh")]
    [InlineData("POST", "/api/v1/auth/customer-account/refresh")]
    [InlineData("POST", "/api/v1/auth/customer-account/logout")]
    [InlineData("GET", "/api/v1/customer-accounts/current")]
    [InlineData("GET", "/api/customer-accounts/current")]
    [InlineData("HEAD", "/api/v1/customer-accounts/current")]
    [InlineData("GET", "/api/v1/auth/user/password-policy")]
    [InlineData("GET", "/api/v1/auth/customer-account/password-policy")]
    [InlineData("GET", "/api/auth/customer-account/password-policy")]
    public async Task InvokeAsync_WithMcpTrue_AllowsRequiredFirstLoginAndAuthEndpoints(
        string method,
        string path
    )
    {
        var reachedNext = false;
        var middleware = new MustChangePasswordMiddleware(_ =>
        {
            reachedNext = true;
            return Task.CompletedTask;
        });

        var context = CreateContext(method, path, new Claim("mcp", "true"));

        await middleware.InvokeAsync(context);

        reachedNext.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Theory]
    [InlineData("POST", RetiredIdentityContract.AuthPath + "/refresh")]
    [InlineData("POST", "/api/auth/" + RetiredIdentityContract.PrincipalType + "/logout")]
    [InlineData("GET", RetiredIdentityContract.AuthPath + "/password-policy")]
    [InlineData("GET", "/api/v1/auth/customer-account/principal")]
    [InlineData("PUT", "/api/v1/customer-accounts/current")]
    [InlineData("DELETE", "/api/v1/customer-accounts/current")]
    [InlineData("POST", "/api/v1/auth/customer-account/password-policy")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("POST", "/api/v1/venues")]
    [InlineData("GET", "/api/v1/auth/account/security")]
    public async Task InvokeAsync_WithMcpTrue_BlocksProtectedEndpointsWith403MustChangePassword(
        string method,
        string path
    )
    {
        var reachedNext = false;
        var middleware = new MustChangePasswordMiddleware(_ =>
        {
            reachedNext = true;
            return Task.CompletedTask;
        });

        var context = CreateContext(method, path, new Claim("mcp", "true"));

        await middleware.InvokeAsync(context);

        reachedNext.Should().BeFalse();
        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var json = await reader.ReadToEndAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("statusCode").GetInt32().Should().Be(403);
        doc.RootElement.GetProperty("errorCode").GetString().Should().Be("MUST_CHANGE_PASSWORD");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task InvokeAsync_WithoutActiveMcp_AllowsNormalRoutesThrough(string? mcpClaimValue)
    {
        var reachedNext = false;
        var middleware = new MustChangePasswordMiddleware(_ =>
        {
            reachedNext = true;
            return Task.CompletedTask;
        });

        var claims = mcpClaimValue is null
            ? Array.Empty<Claim>()
            : new[] { new Claim("mcp", mcpClaimValue) };
        var context = CreateContext("GET", "/api/v1/users", claims);

        await middleware.InvokeAsync(context);

        reachedNext.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }
}
