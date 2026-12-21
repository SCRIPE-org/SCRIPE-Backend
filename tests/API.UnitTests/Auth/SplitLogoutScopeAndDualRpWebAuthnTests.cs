using System.Text;
using API.Controllers;
using API.Extensions;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Unit tests verifying split logout scope (<c>"app"</c> preserves <c>scr.oidc.session</c>,
/// <c>"central"</c> clears all cookies) and Dual-RP WebAuthn readiness with
/// <c>EnableCentralNativeAndPasskeyMigration = false</c> (<c>GAP-05</c>, Decision 2).
/// </summary>
public sealed class SplitLogoutScopeAndDualRpWebAuthnTests
{
    private static AdminAuthController CreateAdminController(
        ISender sender,
        bool centralFederationEnabled
    ) =>
        new(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions { Enabled = centralFederationEnabled })
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request =
                    {
                        Headers =
                        {
                            Cookie = "scr_refresh_token=rt-admin; scr.oidc.session=oidc-1",
                        },
                    },
                },
            },
        };

    [Fact]
    public async Task AdminAndUserLogout_AppScopePreservesOidcCookie_CentralScopeClearsAll()
    {
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<RevokeRefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));

        // 1. Central federation enabled + default/app logoutScope => preserves scr.oidc.session
        var adminAppCtrl = CreateAdminController(sender, centralFederationEnabled: true);
        await adminAppCtrl.Logout(new LogoutRequest("rt-admin", "app"));
        var appHeaders = adminAppCtrl.HttpContext.Response.Headers.SetCookie.ToString();
        appHeaders.Should().Contain("scr_refresh_token=;");
        appHeaders.Should().Contain("scripe_sudo_token=;");
        appHeaders.Should().NotContain("scr.oidc.session");

        // 2. Central federation enabled + omitted logoutScope defaults to app scope
        var userDefaultCtrl = new CustomerAccountAuthController(
            sender,
            MsOptions.Create(new BrandingSettings()),
            MsOptions.Create(new CentralFederationOptions { Enabled = true })
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request = { Headers = { Cookie = "scr_refresh_token=rt-user" } },
                },
            },
        };
        await userDefaultCtrl.Logout();
        var userDefaultHeaders = userDefaultCtrl.HttpContext.Response.Headers.SetCookie.ToString();
        userDefaultHeaders.Should().Contain("scr_refresh_token=;");
        userDefaultHeaders.Should().NotContain("scr.oidc.session");

        // 3. Explicit central logoutScope => clears scr.oidc.session as well
        var adminCentralCtrl = CreateAdminController(sender, centralFederationEnabled: true);
        await adminCentralCtrl.Logout(new LogoutRequest("rt-admin", "central"));
        var centralHeaders = adminCentralCtrl.HttpContext.Response.Headers.SetCookie.ToString();
        centralHeaders.Should().Contain("scr_refresh_token=;");
        centralHeaders.Should().Contain("scr.oidc.session=;");
    }

    [Theory]
    [InlineData("app", false)]
    [InlineData("central", true)]
    public async Task CookieAuthMiddleware_RespectsLogoutScope_On2xxLogoutResponses(
        string logoutScope,
        bool expectOidcDeleted
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        var middleware = new CookieAuthMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status204NoContent;
                return Task.CompletedTask;
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            federationOptions: MsOptions.Create(new CentralFederationOptions { Enabled = true })
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/v1/auth/admin/logout";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(
            Encoding.UTF8.GetBytes($$$"""{"logoutScope":"{{{logoutScope}}}"}""")
        );
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        var setCookie = context.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("scr_refresh_token=;");
        if (expectOidcDeleted)
            setCookie.Should().Contain("scr.oidc.session=;");
        else
            setCookie.Should().NotContain("scr.oidc.session");
    }

    [Fact]
    public async Task DualRpWebAuthnConfig_PreservesAdminScripeOrg_SupportsAuthScripeOrg_AndKeepsMigrationDisabled()
    {
        var apiDir = FindHostApiDirectory();
        apiDir.Should().NotBeNull();

        var filesToVerify = new[]
        {
            "appsettings.example.json",
            "appsettings.json",
            "appsettings.Production.json",
            "appsettings.Development.json",
        }
            .Where(file =>
                file == "appsettings.example.json" || File.Exists(Path.Combine(apiDir!, file))
            )
            .ToArray();

        filesToVerify.Should().Contain("appsettings.example.json");

        foreach (var file in filesToVerify)
        {
            var cfg = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(apiDir!, file), optional: false)
                .Build();
            cfg.GetValue<bool>(
                    "Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration"
                )
                .Should()
                .BeFalse(
                    $"{file} must keep EnableCentralNativeAndPasskeyMigration=false in Slice 3B-2"
                );

            var webAuthn = cfg.GetSection(WebAuthnOptions.SectionName).Get<WebAuthnOptions>();
            webAuthn.Should().NotBeNull();
            webAuthn!.AllowedRpIds.Should().Contain("admin.scripe.org");
            webAuthn.AllowedRpIds.Should().Contain("scripe.org");
            webAuthn.AllowedOrigins.Should().Contain("https://auth.scripe.org");
            webAuthn.AllowedOrigins.Should().Contain("https://scripe.org");

            if (file != "appsettings.Development.json")
            {
                var cors = cfg.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
                cors!.AllowedOrigins.Should().Contain("https://auth.scripe.org");
            }
        }

        // Verify RP ID resolution keeps admin.scripe.org for workspace origins and resolves scripe.org for auth.scripe.org
        var dualRpOptions = new WebAuthnOptions
        {
            RpId = "admin.scripe.org",
            AllowedRpIds = ["admin.scripe.org", "scripe.org"],
            RpName = "SCRIPE",
            Origin = "https://admin.scripe.org",
            AllowedOrigins =
            [
                "https://admin.scripe.org",
                "https://auth.scripe.org",
                "https://scripe.org",
                "https://*.admin.scripe.org",
            ],
        };

        var adminBegin = await CreatePasskeyService("https://ahly.admin.scripe.org", dualRpOptions)
            .BeginRegistrationWithModeAsync(Guid.NewGuid(), "admin1", "Admin One", []);
        adminBegin.Options.RpId.Should().Be("admin.scripe.org");

        var centralBegin = await CreatePasskeyService("https://auth.scripe.org", dualRpOptions)
            .BeginRegistrationWithModeAsync(Guid.NewGuid(), "admin1", "Admin One", []);
        centralBegin.Options.RpId.Should().Be("scripe.org");

        Func<Task> customDomainAct = () =>
            CreatePasskeyService("https://portal.custom-club.com", dualRpOptions)
                .BeginRegistrationWithModeAsync(Guid.NewGuid(), "admin1", "Admin One", []);
        await customDomainAct.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData("/api/v1/auth/admin/refresh", false, false)]
    [InlineData("/api/v1/auth/customer-account/refresh", false, false)]
    [InlineData("/api/v1/auth/sso/handoff", false, true)]
    [InlineData("/api/v1/auth/oidc/complete-workspace-selection", false, true)]
    [InlineData("/api/v1/auth/admin/login", true, true)]
    public async Task CookieAuthMiddleware_PreservesOidcSession_OnRefreshAndFederatedHandoff_WhileClearingOnLogin(
        string requestPath,
        bool expectOidcDeleted,
        bool expectSudoCleared
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        var branding = new BrandingSettings();

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    """{"accessToken":"at-1","refreshToken":"rt-new","staySignedIn":true}"""
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(branding),
            federationOptions: MsOptions.Create(new CentralFederationOptions { Enabled = true })
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = requestPath;
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("api.scripe.org");
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(
            Encoding.UTF8.GetBytes("""{"refreshToken":"rt-old"}""")
        );
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        var setCookie = context.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain($"{branding.RefreshTokenCookie}=rt-new");
        if (expectOidcDeleted)
            setCookie.Should().Contain($"{branding.OidcSessionCookie}=;");
        else
            setCookie.Should().NotContain(branding.OidcSessionCookie);

        if (expectSudoCleared)
            setCookie.Should().Contain("scripe_sudo_token=;");
        else
            setCookie.Should().NotContain("scripe_sudo_token");
    }

    private static Fido2PasskeyService CreatePasskeyService(string origin, WebAuthnOptions options)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Headers.Origin = origin;
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);

        return new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            accessor,
            NullLogger<Fido2PasskeyService>.Instance,
            MsOptions.Create(options),
            env
        );
    }

    private static string? FindHostApiDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Host", "API");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
