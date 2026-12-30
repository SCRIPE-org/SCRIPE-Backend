using System.Security.Claims;
using System.Text;
using API.Controllers;
using API.Extensions;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.QrLogin;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Verifies consistent cookie <c>SameSite</c> and <c>Secure</c> attribute emission across
/// <see cref="CookieAuthMiddleware"/>, <see cref="QrLoginController"/>,
/// <see cref="AccountController"/>, and <see cref="SudoCookieExtensions"/> for Production,
/// Development <c>http://localhost:3000</c>, and Development <c>*.localhost</c> subdomain origins.
/// </summary>
public sealed class AuthCookiePolicyTests
{
    private const string SudoCookieName = "scripe_sudo_token";

    /// <summary>
    /// Verifies that <see cref="CookieAuthMiddleware"/> emits matching <c>SameSite</c> and
    /// <c>Secure</c> attributes across cookie issuance (<c>/login</c>) and eviction (<c>/logout</c>,
    /// including <c>OidcSession</c> and Sudo cleanup) for Production, Development localhost, and
    /// Development <c>*.localhost</c> subdomain requests via <c>Origin</c> or <c>Referer</c>.
    /// </summary>
    /// <param name="environmentName">Host environment name.</param>
    /// <param name="originHeader">Optional incoming <c>Origin</c> header.</param>
    /// <param name="refererHeader">Optional incoming <c>Referer</c> header.</param>
    /// <param name="expectCrossSiteSecure">
    /// Whether <c>SameSite=None; Secure</c> is expected instead of <c>SameSite=Lax</c> without <c>Secure</c>.
    /// </param>
    [Theory]
    [InlineData("Production", null, null, true)]
    [InlineData("Production", "http://localhost:3000", null, true)]
    [InlineData("Production", "http://scripe.localhost:3000", null, true)]
    [InlineData("Staging", "http://localhost:3000", null, true)]
    [InlineData("Development", null, null, false)]
    [InlineData("Development", "http://localhost:3000", null, false)]
    [InlineData("Development", "http://localhost:3000", "http://scripe.localhost:3000/crm", false)]
    [InlineData("Development", "http://localhost.evil.com:3000", null, false)]
    [InlineData("Development", "http://user@scripe.localhost:3000", null, false)]
    [InlineData("Development", "http://scripe.localhost:3000", null, true)]
    [InlineData("Development", null, "http://scripe.localhost:3000/en/crm/pipeline", true)]
    public async Task CookieAuthMiddleware_AppendAndDelete_MatchAttributesAcrossEnvironmentsAndOrigins(
        string environmentName,
        string? originHeader,
        string? refererHeader,
        bool expectCrossSiteSecure
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var branding = Options.Create(new BrandingSettings());
        var cookieOpts = Options.Create(new CookieAuthOptions());

        var loginMiddleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    "{\"accessToken\":\"jwt-1\",\"refreshToken\":\"rt-1\",\"staySignedIn\":true}",
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            cookieOpts,
            branding
        );

        var logoutMiddleware = new CookieAuthMiddleware(
            _ => Task.CompletedTask,
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            cookieOpts,
            branding
        );

        var loginContext = CreateHttpContext(
            HttpMethods.Post,
            "/api/v1/auth/user/login",
            env,
            originHeader,
            refererHeader
        );
        await loginMiddleware.InvokeAsync(loginContext);

        var logoutContext = CreateHttpContext(
            HttpMethods.Post,
            "/api/v1/auth/user/logout",
            env,
            originHeader,
            refererHeader
        );
        await logoutMiddleware.InvokeAsync(logoutContext);

        var setCookies = loginContext.Response.Headers.SetCookie.ToArray();
        var deleteCookies = logoutContext.Response.Headers.SetCookie.ToArray();

        var setRefresh = FindCookieHeader(setCookies, branding.Value.RefreshTokenCookie);
        var deleteRefresh = FindCookieHeader(deleteCookies, branding.Value.RefreshTokenCookie);
        var deleteOidcOnLogin = FindCookieHeader(setCookies, branding.Value.OidcSessionCookie);
        var deleteOidcOnLogout = FindCookieHeader(deleteCookies, branding.Value.OidcSessionCookie);
        var deleteSudoOnLogin = FindCookieHeader(setCookies, SudoCookieName);
        var deleteSudoOnLogout = FindCookieHeader(deleteCookies, SudoCookieName);

        AssertCookieSecurityAttributes(setRefresh, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteRefresh, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteOidcOnLogin, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteOidcOnLogout, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteSudoOnLogin, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteSudoOnLogout, expectCrossSiteSecure);
    }

    /// <summary>
    /// Verifies that <see cref="QrLoginController.CheckStatus"/> applies the same environment and
    /// <c>*.localhost</c> subdomain cookie policy when issuing the refresh token cookie.
    /// </summary>
    /// <param name="environmentName">Host environment name.</param>
    /// <param name="originHeader">Optional incoming <c>Origin</c> header.</param>
    /// <param name="refererHeader">Optional incoming <c>Referer</c> header.</param>
    /// <param name="expectCrossSiteSecure">
    /// Whether <c>SameSite=None; Secure</c> is expected instead of <c>SameSite=Lax</c> without <c>Secure</c>.
    /// </param>
    [Theory]
    [InlineData("Production", null, null, true)]
    [InlineData("Development", "http://localhost:3000", null, false)]
    [InlineData("Development", "http://scripe.localhost:3000", null, true)]
    [InlineData("Development", null, "http://scripe.localhost:3000/login", true)]
    public async Task QrLoginController_CheckStatus_EmitsConsistentCookieSecurityAttributes(
        string environmentName,
        string? originHeader,
        string? refererHeader,
        bool expectCrossSiteSecure
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<CheckQrSessionStatusCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<QrSessionStatusResponse>.Success(
                    new QrSessionStatusResponse(
                        Status: "approved",
                        AccessToken: "jwt-qr",
                        ExpiresAt: DateTime.UtcNow.AddMinutes(15),
                        ApproverName: "User",
                        UserProfile: null,
                        DefaultRedirectPath: "/dashboard",
                        RefreshToken: "qr-rt-1",
                        StaySignedIn: true
                    )
                )
            );

        var branding = Options.Create(new BrandingSettings());
        var httpContext = CreateHttpContext(
            HttpMethods.Get,
            "/api/v1/auth/qr-login/session/s1/status",
            env,
            originHeader,
            refererHeader
        );

        var controller = new QrLoginController(mediator, env, branding)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await controller.CheckStatus("s1", CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        var refreshCookie = FindCookieHeader(
            httpContext.Response.Headers.SetCookie.ToArray(),
            branding.Value.RefreshTokenCookie
        );
        AssertCookieSecurityAttributes(refreshCookie, expectCrossSiteSecure);
    }

    /// <summary>
    /// Verifies that <see cref="AccountController.UpdateSecurity"/> lockdown eviction and
    /// <see cref="SudoCookieExtensions"/> issuance/clearance emit matching <c>SameSite</c> and
    /// <c>Secure</c> attributes across Production, Development localhost, and Development
    /// <c>*.localhost</c> subdomain requests.
    /// </summary>
    /// <param name="environmentName">Host environment name.</param>
    /// <param name="originHeader">Optional incoming <c>Origin</c> header.</param>
    /// <param name="refererHeader">Optional incoming <c>Referer</c> header.</param>
    /// <param name="expectCrossSiteSecure">
    /// Whether <c>SameSite=None; Secure</c> is expected instead of <c>SameSite=Lax</c> without <c>Secure</c>.
    /// </param>
    [Theory]
    [InlineData("Production", null, null, true)]
    [InlineData("Development", "http://localhost:3000", null, false)]
    [InlineData("Development", "http://scripe.localhost:3000", null, true)]
    [InlineData("Development", null, "http://scripe.localhost:3000/account/security", true)]
    public async Task AccountLockdownAndSudoCookies_EmitMatchingSetAndDeleteAttributes(
        string environmentName,
        string? originHeader,
        string? refererHeader,
        bool expectCrossSiteSecure
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<VerifySudoCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<SudoVerifyResponseDto>.Success(
                    new SudoVerifyResponseDto(
                        IsActive: true,
                        SudoToken: "v1.sudo.sig",
                        ExpiresAtUtc: DateTime.UtcNow.AddMinutes(15),
                        MethodUsed: "password",
                        ExpiresInSeconds: 900,
                        MandatoryFactorPolicy: "StandardPasswordOrMfa"
                    )
                )
            );
        sender
            .Send(Arg.Any<UpdateAccountSecurityCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result<AccountSecurityDto>.Success(
                    new AccountSecurityDto(
                        85,
                        true,
                        5,
                        DateTime.UtcNow.AddDays(-10),
                        false,
                        null,
                        [],
                        false,
                        null,
                        [],
                        "127.0.0.1",
                        true
                    )
                )
            );

        var sudoContext = CreateHttpContext(
            HttpMethods.Post,
            "/api/v1/auth/sudo/verify",
            env,
            originHeader,
            refererHeader
        );
        var sudoController = new SudoController(sender)
        {
            ControllerContext = new ControllerContext { HttpContext = sudoContext },
        };
        var verifyResult = await sudoController.Verify(
            new VerifySudoRequest("password", Password: "secret"),
            CancellationToken.None
        );
        verifyResult.Should().BeOfType<OkObjectResult>();

        var branding = Options.Create(new BrandingSettings());
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        var lockdownContext = CreateHttpContext(
            HttpMethods.Put,
            "/api/v1/account/security",
            env,
            originHeader,
            refererHeader
        );
        lockdownContext.User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())])
        );

        var accountController = new AccountController(sender, currentUser, branding, env)
        {
            ControllerContext = new ControllerContext { HttpContext = lockdownContext },
        };

        var lockdownResult = await accountController.UpdateSecurity(
            new UpdateAccountSecurityRequest(
                TriggerEmergencyLockdown: true,
                LockdownConfirmationPhrase: "LOCK"
            ),
            CancellationToken.None
        );
        lockdownResult.Should().BeOfType<OkObjectResult>();

        var setSudo = FindCookieHeader(
            sudoContext.Response.Headers.SetCookie.ToArray(),
            SudoCookieName
        );
        var deleteCookies = lockdownContext.Response.Headers.SetCookie.ToArray();
        var deleteRefresh = FindCookieHeader(deleteCookies, branding.Value.RefreshTokenCookie);
        var deleteUserRefresh = FindCookieHeader(deleteCookies, "scr.user.refresh");
        var retiredRefresh = FindCookieHeader(deleteCookies, "scr.admin.refresh");
        var retiredAccess = FindCookieHeader(deleteCookies, "scr.admin.access");
        var deleteSudo = FindCookieHeader(deleteCookies, SudoCookieName);

        AssertCookieSecurityAttributes(setSudo, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteRefresh, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteUserRefresh, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(retiredRefresh, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(retiredAccess, expectCrossSiteSecure);
        AssertCookieSecurityAttributes(deleteSudo, expectCrossSiteSecure);
    }

    private static DefaultHttpContext CreateHttpContext(
        string method,
        string path,
        IWebHostEnvironment env,
        string? originHeader,
        string? refererHeader
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(env);
        services.AddSingleton<IHostEnvironment>(env);

        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (originHeader is not null)
        {
            context.Request.Headers.Origin = originHeader;
        }

        if (refererHeader is not null)
        {
            context.Request.Headers.Referer = refererHeader;
        }

        return context;
    }

    private static string FindCookieHeader(string?[] headers, string cookieName)
    {
        var match = headers.FirstOrDefault(h =>
            !string.IsNullOrEmpty(h)
            && h.StartsWith($"{cookieName}=", StringComparison.OrdinalIgnoreCase)
        );
        match.Should().NotBeNull($"expected Set-Cookie header for '{cookieName}'");
        return match!;
    }

    private static void AssertCookieSecurityAttributes(
        string setCookieHeader,
        bool expectCrossSiteSecure
    )
    {
        setCookieHeader.Should().Contain("httponly");

        if (expectCrossSiteSecure)
        {
            setCookieHeader.Should().Contain("samesite=none");
            setCookieHeader.Should().Contain("; secure");
        }
        else
        {
            setCookieHeader.Should().Contain("samesite=lax");
            setCookieHeader.Should().NotContain("; secure");
        }
    }
}
