using System.Security.Claims;
using System.Text;
using System.Text.Json;
using API.Middleware;
using API.Security;
using AstraFlow.Assertions;
using Core.Application.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests for <see cref="CorsOriginValidator"/> development subdomain handling,
/// narrowed <see cref="CsrfMiddleware"/> exemptions, and <see cref="CookieAuthMiddleware"/>
/// SSO callback / workspace selection / StaySignedIn cookie persistence.
/// </summary>
public sealed class AuthMiddlewareHardeningTests
{
    [Theory]
    [InlineData("http://localhost:3000", true)]
    [InlineData("https://localhost:3000", true)]
    [InlineData("http://acme.localhost:3000", true)]
    [InlineData("http://a.b.localhost:3000", true)]
    [InlineData("http://localhost.evil.com:3000", false)]
    [InlineData("http://evil-localhost:3000", false)]
    [InlineData("http://user@acme.localhost:3000", false)]
    [InlineData("http://acme.localhost:4000", false)]
    [InlineData("http://evil.com", false)]
    public void CorsOriginValidator_DevelopmentMode_AllowsTenantSubdomainsAndBlocksLookalikes(
        string origin,
        bool expected
    )
    {
        CorsOriginValidator
            .IsDevelopmentOriginAllowed(origin, ["https://admin.scripe.org"])
            .Should()
            .Be(expected);
    }

    [Fact]
    public async Task CsrfMiddleware_ExemptsSamlAcsAndSsoOnly_EnforcesCsrfOnOidcAndLinkRoutes()
    {
        var nextCalled = 0;
        var mw = new CsrfMiddleware(
            _ =>
            {
                nextCalled++;
                return Task.CompletedTask;
            },
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions
            {
                HmacSecret = new string('k', 32),
                AllowDevelopmentLocalhostOrigins = true,
                TrustedOrigins = ["https://admin.scripe.org"],
            }
        );

        // External IdP SAML ACS POST (cross-site navigate, no CSRF header) => allowed through.
        var samlAcsCtx = new DefaultHttpContext();
        samlAcsCtx.Request.Method = HttpMethods.Post;
        samlAcsCtx.Request.Path = "/api/v1/auth/saml/acs/provider-1";
        samlAcsCtx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        samlAcsCtx.Request.Headers["Sec-Fetch-Mode"] = "navigate";
        await mw.InvokeAsync(samlAcsCtx);
        samlAcsCtx.Response.StatusCode.Should().Be(200);
        nextCalled.Should().Be(1);

        // External SP SAML SSO POST => allowed through.
        var samlSsoCtx = new DefaultHttpContext();
        samlSsoCtx.Request.Method = HttpMethods.Post;
        samlSsoCtx.Request.Path = "/api/v1/auth/saml/sso";
        samlSsoCtx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        samlSsoCtx.Request.Headers["Sec-Fetch-Mode"] = "navigate";
        await mw.InvokeAsync(samlSsoCtx);
        samlSsoCtx.Response.StatusCode.Should().Be(200);
        nextCalled.Should().Be(2);

        // Cookie-authenticated SPA POST to OIDC callback or initiate-link without CSRF header => 403.
        foreach (
            var path in new[]
            {
                "/api/v1/auth/oidc/callback",
                "/api/v1/auth/oidc/complete-workspace-selection",
                "/api/v1/auth/admin/external-logins/initiate-link",
                "/api/v1/auth/saml/callback",
            }
        )
        {
            var ctx = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", "j1")], "cookie")),
            };
            ctx.Request.Method = HttpMethods.Post;
            ctx.Request.Path = path;
            ctx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
            ctx.Request.Headers["Sec-Fetch-Mode"] = "cors";
            ctx.Request.Headers.Origin = "http://acme.localhost:3000";
            await mw.InvokeAsync(ctx);
            ctx.Response.StatusCode.Should().Be(403, $"{path} must stay CSRF-protected");
        }

        // Cross-site cors from untrusted lookalike localhost origin => 403 even before auth.
        var untrustedOriginCtx = new DefaultHttpContext();
        untrustedOriginCtx.Request.Method = HttpMethods.Post;
        untrustedOriginCtx.Request.Path = "/api/v1/auth/oidc/callback";
        untrustedOriginCtx.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        untrustedOriginCtx.Request.Headers["Sec-Fetch-Mode"] = "cors";
        untrustedOriginCtx.Request.Headers.Origin = "http://localhost.evil.com:3000";
        await mw.InvokeAsync(untrustedOriginCtx);
        untrustedOriginCtx.Response.StatusCode.Should().Be(403);
    }

    [Theory]
    [InlineData("/api/v1/auth/oidc/callback", true)]
    [InlineData("/api/v1/auth/oidc/complete-workspace-selection", false)]
    [InlineData("/api/v1/auth/saml/callback", true)]
    [InlineData("/api/v1/auth/admin/2fa/verify", true)]
    public async Task CookieAuthMiddleware_MovesRefreshTokenToCookie_HonorsStaySignedIn_AndStripsSecrets(
        string path,
        bool staySignedIn
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);

        var mw = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json";
                var payload = JsonSerializer.Serialize(
                    new
                    {
                        accessToken = "jwt-1",
                        refreshToken = "refresh-secret-1",
                        staySignedIn,
                    }
                );
                await ctx.Response.WriteAsync(payload, Encoding.UTF8);
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Microsoft.Extensions.Options.Options.Create(new CookieAuthOptions()),
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings())
        );

        var http = new DefaultHttpContext();
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = path;
        http.Response.Body = new MemoryStream();

        await mw.InvokeAsync(http);

        var cookieHeader = http.Response.Headers.SetCookie.ToString();
        cookieHeader
            .Should()
            .Contain($"{new BrandingSettings().RefreshTokenCookie}=refresh-secret-1");
        cookieHeader.Should().Contain("httponly");
        if (staySignedIn)
            cookieHeader.Should().Contain("max-age=");
        else
            cookieHeader.Should().NotContain("max-age=");

        http.Response.Body.Position = 0;
        using var doc = JsonDocument.Parse(http.Response.Body);
        doc.RootElement.TryGetProperty("refreshToken", out _).Should().BeFalse();
        doc.RootElement.TryGetProperty("staySignedIn", out _).Should().BeFalse();
        doc.RootElement.GetProperty("accessToken").GetString().Should().Be("jwt-1");
    }

    [Fact]
    public async Task CookieAuthMiddleware_SkipsCookie_WhenRequires2FAWithEmptyRefreshToken()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);

        var mw = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = 200;
                await ctx.Response.WriteAsync(
                    JsonSerializer.Serialize(
                        new
                        {
                            accessToken = "",
                            refreshToken = "",
                            requires2FA = true,
                            twoFactorPendingToken = "pending-tok",
                            staySignedIn = true,
                        }
                    )
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Microsoft.Extensions.Options.Options.Create(new CookieAuthOptions()),
            Microsoft.Extensions.Options.Options.Create(new BrandingSettings())
        );

        var http = new DefaultHttpContext();
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = "/api/v1/auth/oidc/callback";
        http.Response.Body = new MemoryStream();

        await mw.InvokeAsync(http);

        http.Response.Headers.SetCookie.ToString().Should().BeEmpty();
        http.Response.Body.Position = 0;
        using var doc = JsonDocument.Parse(http.Response.Body);
        doc.RootElement.GetProperty("twoFactorPendingToken").GetString().Should().Be("pending-tok");
    }
}
