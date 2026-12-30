using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using API.Controllers;
using API.Extensions;
using API.Middleware;
using API.Security;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Host/API controller, CORS, CSRF, session-relay, interactive URL decoupling, and configuration
/// regression tests for central authentication origin compatibility (<c>https://auth.scripe.org</c>).
/// </summary>
public sealed class CentralAuthOriginControllersAndMiddlewareTests
{
    private const string AuthOrigin = "https://auth.scripe.org";

    [Fact]
    public async Task UserAndUserControllers_ForwardOriginAndExpectedPrincipalTypeOnLoginAndRefresh()
    {
        var mediator = Substitute.For<ISender>();
        UserLoginCommand? capturedUserLogin = null;
        CustomerAccountLoginCommand? capturedCustomerAccountLogin = null;
        var capturedRefreshes = new List<RefreshTokenCommand>();

        mediator
            .Send(Arg.Any<UserLoginCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedUserLogin = ci.ArgAt<UserLoginCommand>(0);
                return Result.Success(
                    new TokenResponse("at-a", "rt-a", DateTime.UtcNow.AddMinutes(15))
                );
            });
        mediator
            .Send(Arg.Any<CustomerAccountLoginCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedCustomerAccountLogin = ci.ArgAt<CustomerAccountLoginCommand>(0);
                return Result.Success(
                    new TokenResponse("at-u", "rt-u", DateTime.UtcNow.AddMinutes(15))
                );
            });
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedRefreshes.Add(ci.ArgAt<RefreshTokenCommand>(0));
                return Result.Success(
                    new TokenResponse("at-r", "rt-r", DateTime.UtcNow.AddMinutes(15))
                );
            });

        var userHttp = new DefaultHttpContext();
        userHttp.Request.Headers.Origin = AuthOrigin;
        var userController = new UserAuthController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = userHttp },
        };

        (
            await userController.Login(
                new UserLoginRequest("admin@ahly.test", "Pass#1234", "enc-ahly", "Browser")
            )
        )
            .Should()
            .BeOfType<OkObjectResult>();
        capturedUserLogin.Should().NotBeNull();
        capturedUserLogin!.RequestOrigin.Should().Be(AuthOrigin);

        (await userController.RefreshToken(new RefreshTokenRequest("rt-user")))
            .Should()
            .BeOfType<OkObjectResult>();

        var customerAccountHttp = new DefaultHttpContext();
        customerAccountHttp.Request.Headers.Origin = "https://ahly.admin.scripe.org";
        var customerAccountController = new CustomerAccountAuthController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = customerAccountHttp },
        };

        (
            await customerAccountController.Login(
                new LoginRequest("member1", "Pass#1234", "Browser", StaySignedIn: false)
            )
        )
            .Should()
            .BeOfType<OkObjectResult>();
        capturedCustomerAccountLogin.Should().NotBeNull();
        capturedCustomerAccountLogin!.RequestOrigin.Should().Be("https://ahly.admin.scripe.org");

        (await customerAccountController.RefreshToken(new RefreshTokenRequest("rt-user")))
            .Should()
            .BeOfType<OkObjectResult>();

        capturedRefreshes.Should().HaveCount(2);
        capturedRefreshes[0].RequestOrigin.Should().Be(AuthOrigin);
        capturedRefreshes[0].ExpectedPrincipalType.Should().Be("user");
        capturedRefreshes[1].RequestOrigin.Should().Be("https://ahly.admin.scripe.org");
        capturedRefreshes[1].ExpectedPrincipalType.Should().Be("customer_account");
    }

    [Fact]
    public async Task CorsAndCsrf_AllowAuthScripeOrgAndVerifiedDomains_WhileBlockingLookalikesAndMissingOriginCookies()
    {
        var allowedOrigins = new[]
        {
            "https://admin.scripe.org",
            AuthOrigin,
            "https://scripe.admin.scripe.org",
            "https://*.admin.scripe.org",
        };

        CorsOriginValidator.IsAllowed(AuthOrigin, allowedOrigins).Should().BeTrue();
        CorsOriginValidator.IsAllowed($"{AuthOrigin}:8443", allowedOrigins).Should().BeFalse();
        CorsOriginValidator.IsAllowed("http://auth.scripe.org", allowedOrigins).Should().BeFalse();
        CorsOriginValidator
            .IsAllowed("https://ahly.admin.evil.com", allowedOrigins)
            .Should()
            .BeFalse();
        CorsOriginValidator
            .IsAllowed("https://evil.ahly.admin.scripe.org", allowedOrigins)
            .Should()
            .BeFalse();

        var corsOptions = new CorsOptions();
        corsOptions.AddPolicy(
            "AuthPolicy",
            b => b.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()
        );

        var verifiedEvaluator = Substitute.For<IVerifiedOriginEvaluator>();
        verifiedEvaluator
            .IsVerifiedOriginAsync("https://portal.ahly.com", Arg.Any<CancellationToken>())
            .Returns(true);

        var sp = new ServiceCollection()
            .AddSingleton(
                MsOptions.Create(
                    new CentralFederationOptions
                    {
                        Enabled = true,
                        EnableDynamicVerifiedDomainCorsAndCsrf = true,
                    }
                )
            )
            .AddSingleton(verifiedEvaluator)
            .BuildServiceProvider();

        var corsProvider = new DynamicVerifiedCorsPolicyProvider(MsOptions.Create(corsOptions));
        var authCorsCtx = new DefaultHttpContext { RequestServices = sp };
        authCorsCtx.Request.Headers.Origin = AuthOrigin;
        var resolvedAuthCors = await corsProvider.GetPolicyAsync(authCorsCtx, "AuthPolicy");
        resolvedAuthCors.Should().NotBeNull();
        resolvedAuthCors!.IsOriginAllowed(AuthOrigin).Should().BeTrue();
        resolvedAuthCors.IsOriginAllowed("https://ahly.admin.evil.com").Should().BeFalse();

        var nextCalled = 0;
        var csrf = new CsrfMiddleware(
            _ =>
            {
                nextCalled++;
                return Task.CompletedTask;
            },
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions
            {
                HmacSecret = new string('s', 40),
                TrustedOrigins = new HashSet<string>(
                    allowedOrigins,
                    StringComparer.OrdinalIgnoreCase
                ),
            }
        );

        // 1. Origin-less cookie-authenticated refresh MUST fail closed with 403
        var missingOriginRefresh = new DefaultHttpContext
        {
            RequestServices = sp,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", "j-1")], "cookie")),
        };
        missingOriginRefresh.Request.Method = HttpMethods.Post;
        missingOriginRefresh.Request.Path = "/api/v1/auth/user/refresh";
        missingOriginRefresh.Request.Headers.Cookie = "scr_refresh_token=rt-cookie";
        await csrf.InvokeAsync(missingOriginRefresh);
        missingOriginRefresh.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        // 2. Lookalike .admin.evil.com origin on cookie-bearing request MUST fail with 403
        var lookalikeCtx = new DefaultHttpContext
        {
            RequestServices = sp,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", "j-2")], "cookie")),
        };
        lookalikeCtx.Request.Method = HttpMethods.Post;
        lookalikeCtx.Request.Path = "/api/v1/auth/user/login";
        lookalikeCtx.Request.Headers.Origin = "https://ahly.admin.evil.com";
        lookalikeCtx.Request.Headers.Cookie = "scr_refresh_token=rt-cookie";
        await csrf.InvokeAsync(lookalikeCtx);
        lookalikeCtx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);

        // 3. https://auth.scripe.org with valid CSRF double-submit token passes CSRF gate
        var getTokenCtx = new DefaultHttpContext { RequestServices = sp };
        getTokenCtx.Request.Method = HttpMethods.Get;
        getTokenCtx.Request.Scheme = "https";
        getTokenCtx.Request.Path = "/api/v1/auth/user/principal";
        await csrf.InvokeAsync(getTokenCtx);
        var issuedToken = getTokenCtx.Response.Headers["X-CSRF-Token"].ToString();
        issuedToken.Should().NotBeNullOrWhiteSpace();
        nextCalled = 0;

        var authLoginCtx = new DefaultHttpContext { RequestServices = sp };
        authLoginCtx.Request.Method = HttpMethods.Post;
        authLoginCtx.Request.Scheme = "https";
        authLoginCtx.Request.Path = "/api/v1/auth/user/login";
        authLoginCtx.Request.Headers.Origin = AuthOrigin;
        authLoginCtx.Request.Headers.Cookie = $"__Host-XSRF-TOKEN={issuedToken}";
        authLoginCtx.Request.Headers["X-XSRF-TOKEN"] = issuedToken;
        await csrf.InvokeAsync(authLoginCtx);
        authLoginCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        nextCalled.Should().Be(1);

        // 4. Signed S2S SessionRelayAuthenticator bypasses browser CSRF safely on custom-domain relay
        var relaySecret = new string('r', 40);
        var relaySp = new ServiceCollection()
            .AddSingleton<ICacheService>(
                new MemoryCacheService(
                    new MemoryCache(new MemoryCacheOptions()),
                    NullLogger<MemoryCacheService>.Instance
                )
            )
            .AddSingleton(
                MsOptions.Create(
                    new CentralFederationOptions
                    {
                        Enabled = true,
                        EnableDynamicVerifiedDomainCorsAndCsrf = true,
                        EnableCustomDomainFirstPartySessionRelay = true,
                        SessionRelayHmacSecret = relaySecret,
                    }
                )
            )
            .AddSingleton(
                new SessionRelayAuthenticator(
                    MsOptions.Create(
                        new CentralFederationOptions
                        {
                            Enabled = true,
                            EnableCustomDomainFirstPartySessionRelay = true,
                            SessionRelayHmacSecret = relaySecret,
                        }
                    ),
                    NullLogger<SessionRelayAuthenticator>.Instance,
                    new MemoryCacheService(
                        new MemoryCache(new MemoryCacheOptions()),
                        NullLogger<MemoryCacheService>.Instance
                    )
                )
            )
            .BuildServiceProvider();

        var body = """{"refreshToken":"rt-1"}""";
        var relayNonce = "nonce-central-auth-relay-123";
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var bodySha = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body)))
            .ToLowerInvariant();
        var canonical =
            $"POST\n/api/v1/auth/user/refresh\n{bodySha}\n{relayNonce}\n{ts}\n203.0.113.20";
        var sig = Convert
            .ToHexString(
                HMACSHA256.HashData(
                    Encoding.UTF8.GetBytes(relaySecret),
                    Encoding.UTF8.GetBytes(canonical)
                )
            )
            .ToLowerInvariant();

        var relayCtx = new DefaultHttpContext { RequestServices = relaySp };
        relayCtx.Request.Method = HttpMethods.Post;
        relayCtx.Request.Path = "/api/v1/auth/user/refresh";
        relayCtx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        relayCtx.Request.Headers[SessionRelayAuthenticator.TimestampHeader] = ts;
        relayCtx.Request.Headers[SessionRelayAuthenticator.NonceHeader] = relayNonce;
        relayCtx.Request.Headers[SessionRelayAuthenticator.ClientIpHeader] = "203.0.113.20";
        relayCtx.Request.Headers[SessionRelayAuthenticator.SignatureHeader] = sig;
        await csrf.InvokeAsync(relayCtx);
        relayCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        nextCalled.Should().Be(2);
    }

    [Fact]
    public async Task OidcClientCallback_RejectsLookalikeTenantSubdomain_AndAllowsAuthOrigin()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                new OidcAuthResult(
                    RequiresWorkspaceSelection: false,
                    Type: "user",
                    AccessToken: "at",
                    RefreshToken: "rt",
                    ExpiresAt: DateTime.UtcNow.AddMinutes(15),
                    TargetTenantId: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                    TargetTenantCode: "ahly"
                )
            );

        var tenancy = MsOptions.Create(
            new TenancySettings
            {
                PlatformDomain = "admin.scripe.org",
                FrontendBaseUrl = "https://admin.scripe.org",
                AuthBaseUrl = AuthOrigin,
            }
        );
        var ownershipValidator = new TenantOriginOwnershipValidator(null, tenancy);

        var err = await ownershipValidator.ValidateAsync(
            new Uri("https://ahly.admin.evil.com"),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "ahly"
        );
        err.Should().NotBeNull();
        err!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        var okCentralErr = await ownershipValidator.ValidateAsync(
            new Uri(AuthOrigin),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "ahly"
        );
        okCentralErr.Should().BeNull();

        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.IsLocalUrl(Arg.Any<string>()).Returns(true);
        var platformUrlResolver = Substitute.For<ITenantUrlResolver>();
        platformUrlResolver.GetPlatformUrl(string.Empty).Returns("https://admin.scripe.org");

        var coupledHttp = new DefaultHttpContext();
        coupledHttp.Request.Scheme = "https";
        coupledHttp.Request.Host = new HostString("api.scripe.org");
        var coupledCtrl = new OidcLoginController(
            mediator,
            new ConfigurationBuilder().Build(),
            MsOptions.Create(new BrandingSettings()),
            platformUrlResolver,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    DecoupleIdpInteractiveFrontendUrl = false,
                }
            ),
            tenancy
        )
        {
            ControllerContext = new ControllerContext { HttpContext = coupledHttp },
            Url = urlHelper,
        };
        var coupledRedirect = await coupledCtrl.Login("/connect/authorize?client_id=c1");
        coupledRedirect
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject.Url.Should()
            .StartWith("https://admin.scripe.org/login?redirect=");

        var decoupledHttp = new DefaultHttpContext();
        decoupledHttp.Request.Scheme = "https";
        decoupledHttp.Request.Host = new HostString("api.scripe.org");
        var loginCtrl = new OidcLoginController(
            mediator,
            new ConfigurationBuilder().Build(),
            MsOptions.Create(new BrandingSettings()),
            platformUrlResolver,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    DecoupleIdpInteractiveFrontendUrl = true,
                }
            ),
            tenancy
        )
        {
            ControllerContext = new ControllerContext { HttpContext = decoupledHttp },
            Url = urlHelper,
        };
        var loginRedirect = await loginCtrl.Login("/connect/authorize?client_id=c1");
        loginRedirect
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject.Url.Should()
            .StartWith($"{AuthOrigin}/login?redirect=");
    }

    [Fact]
    public void ExampleConfigs_AllIncludeAuthScripeOrgInCorsAndWebAuthnAllowedOrigins()
    {
        var repoRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var apiDir = Path.Combine(repoRoot, "src", "Host", "API");

        var files = new[]
        {
            "appsettings.example.json",
            "appsettings.Production.example.json",
            "appsettings.Oracle.example.json",
            "appsettings.PostgreSQL.example.json",
        };

        foreach (var file in files)
        {
            var cfg = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(apiDir, file), optional: false)
                .Build();
            var cors = cfg.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
            cors.Should().NotBeNull($"{file} should define Cors settings");
            cors!
                .AllowedOrigins.Should()
                .Contain(AuthOrigin, $"{file} Cors must allow {AuthOrigin}");

            if (file != "appsettings.Production.example.json")
            {
                var webAuthn = cfg.GetSection(WebAuthnOptions.SectionName).Get<WebAuthnOptions>();
                webAuthn.Should().NotBeNull();
                webAuthn!
                    .AllowedOrigins.Should()
                    .Contain(AuthOrigin, $"{file} WebAuthn must allow {AuthOrigin}");
            }
        }
    }
}
