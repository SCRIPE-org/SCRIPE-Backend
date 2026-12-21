using System.Text;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying <see cref="CookieAuthMiddleware"/> preserves caller session cookies
/// on sibling-session revocation (<c>/sessions/revoke-all</c>) and only clears cookies on successful
/// (<c>2xx</c>/<c>3xx</c>) <c>/logout</c> responses (<c>SESS-01</c>).
/// </summary>
public sealed class CookieAuthMiddlewareRevocationTests
{
    private static CookieAuthMiddleware CreateMiddleware(
        RequestDelegate next,
        CookieAuthOptions? cookieOptions = null
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        return new CookieAuthMiddleware(
            next,
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Options.Create(cookieOptions ?? new CookieAuthOptions()),
            Options.Create(new BrandingSettings())
        );
    }

    private static DefaultHttpContext CreateRequest(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    [Theory]
    [InlineData("/api/v1/auth/admin/sessions/revoke-all")]
    [InlineData("/api/v1/auth/customer-account/sessions/revoke-all")]
    public async Task InvokeAsync_ShouldPreserveCallerCookies_OnRevokeAllOtherSessions(string path)
    {
        var middleware = CreateMiddleware(ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });

        var context = CreateRequest(path);
        await middleware.InvokeAsync(context);

        context.Response.Headers.SetCookie.ToString().Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatusCodes.Status200OK)]
    [InlineData(StatusCodes.Status204NoContent)]
    [InlineData(StatusCodes.Status302Found)]
    public async Task InvokeAsync_ShouldClearAuthCookies_WhenLogoutReturns2xxOr3xx(int statusCode)
    {
        var branding = new BrandingSettings();
        var middleware = CreateMiddleware(ctx =>
        {
            ctx.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        });

        var context = CreateRequest("/api/v1/auth/admin/logout");
        await middleware.InvokeAsync(context);

        var setCookie = context.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain(branding.RefreshTokenCookie);
        setCookie.Should().Contain(branding.OidcSessionCookie);
        setCookie.Should().Contain("scripe_sudo_token");
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status401Unauthorized)]
    [InlineData(StatusCodes.Status403Forbidden)]
    [InlineData(StatusCodes.Status500InternalServerError)]
    public async Task InvokeAsync_ShouldPreserveAuthCookies_WhenLogoutFailsWithNonSuccessStatus(
        int statusCode
    )
    {
        var middleware = CreateMiddleware(ctx =>
        {
            ctx.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        });

        var context = CreateRequest("/api/v1/auth/admin/logout");
        await middleware.InvokeAsync(context);

        context.Response.Headers.SetCookie.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_ShouldPreserveAuthCookies_WhenInterceptedLogoutJsonFails()
    {
        var opts = new CookieAuthOptions
        {
            TokenResponseSuffixes = ["/login", "/logout"],
            CookieClearSuffixes = ["/logout"],
        };
        var middleware = CreateMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync("{\"error\":\"downstream failure\"}", Encoding.UTF8);
            },
            opts
        );

        var context = CreateRequest("/api/v1/auth/admin/logout");
        await middleware.InvokeAsync(context);

        context.Response.Headers.SetCookie.ToString().Should().BeEmpty();
    }
}
