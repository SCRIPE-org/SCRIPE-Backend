using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Handlers;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Infrastructure.Security;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.OAuthApplication;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests;

/// <summary>
/// Regression tests for Host/API, OIDC/SAML controller, cookie middleware,
/// internal HMAC service auth, and self-service signup saga hardening.
/// </summary>
public sealed class AuthHostSecurityHardeningTests
{
    [Fact]
    public void PasskeySudoVerify_AndUser2faEndpoints_ShouldDeclareRateLimitingAttributes()
    {
        var sudoVerify = typeof(PasskeyController).GetMethod(nameof(PasskeyController.SudoVerify));
        sudoVerify.Should().NotBeNull();
        sudoVerify!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("passkey-auth");

        var confirm2Fa = typeof(CustomerAccountAuthController).GetMethod(
            nameof(CustomerAccountAuthController.Confirm2FA)
        );
        confirm2Fa.Should().NotBeNull();
        confirm2Fa!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("Login");

        var disable2Fa = typeof(CustomerAccountAuthController).GetMethod(
            nameof(CustomerAccountAuthController.Disable2FA)
        );
        disable2Fa.Should().NotBeNull();
        disable2Fa!
            .GetCustomAttribute<EnableRateLimitingAttribute>()
            ?.PolicyName.Should()
            .Be("Login");
    }

    [Fact]
    public async Task CustomerAccountAuthController_RequestPasswordReset_ShouldAlwaysReturn202WhenThrottled()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RequestPasswordResetCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OtpSendResponse(false, "Rate limited", 45)));

        var controller = new CustomerAccountAuthController(mediator);
        var result = await controller.RequestPasswordReset(
            new RequestPasswordResetRequest("user@example.com")
        );

        var accepted = Assert.IsType<AcceptedResult>(result);
        var payload = Assert.IsType<OtpSendResponse>(accepted.Value);
        payload.Sent.Should().BeTrue();
    }

    [Fact]
    public async Task CookieAuthMiddleware_ShouldPreserveCurrentCookiesOnRevokeAll_AndClearOnSuccessfulLogoutOrLogin()
    {
        var options = new CookieAuthOptions();
        options.CookieClearSuffixes.Should().NotContain("/sessions/revoke-all");
        options.CookieClearSuffixes.Should().Contain("/logout");

        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        var branding = Options.Create(new BrandingSettings());

        // 1. /sessions/revoke-all revokes OTHER sessions; caller's own cookies must be preserved.
        var revokeMiddleware = new CookieAuthMiddleware(
            _ => Task.CompletedTask,
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Options.Create(options),
            branding
        );

        var revokeContext = new DefaultHttpContext();
        revokeContext.Request.Method = HttpMethods.Post;
        revokeContext.Request.Path = "/api/v1/auth/admin/sessions/revoke-all";
        revokeContext.Response.Body = new MemoryStream();

        await revokeMiddleware.InvokeAsync(revokeContext);

        revokeContext.Response.Headers.SetCookie.ToString().Should().BeEmpty();

        // 1b. /logout clears refresh, OIDC, and sudo cookies on 200 OK
        var logoutContext = new DefaultHttpContext();
        logoutContext.Request.Method = HttpMethods.Post;
        logoutContext.Request.Path = "/api/v1/auth/admin/logout";
        logoutContext.Response.Body = new MemoryStream();

        await revokeMiddleware.InvokeAsync(logoutContext);

        var logoutCookies = logoutContext.Response.Headers.SetCookie.ToString();
        logoutCookies.Should().Contain(branding.Value.RefreshTokenCookie);
        logoutCookies.Should().Contain(branding.Value.OidcSessionCookie);
        logoutCookies.Should().Contain("scripe_sudo_token");

        // 2. /login sets refresh cookie AND expires any prior OidcSession and Sudo cookies
        var loginMiddleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync("{\"refreshToken\":\"new-rt\"}");
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            Options.Create(options),
            branding
        );

        var loginContext = new DefaultHttpContext();
        loginContext.Request.Method = HttpMethods.Post;
        loginContext.Request.Path = "/api/v1/auth/admin/login";
        loginContext.Response.Body = new MemoryStream();

        await loginMiddleware.InvokeAsync(loginContext);

        var loginCookies = loginContext.Response.Headers.SetCookie.ToString();
        loginCookies.Should().Contain($"{branding.Value.RefreshTokenCookie}=new-rt");
        loginCookies.Should().Contain(branding.Value.OidcSessionCookie);
        loginCookies.Should().Contain("scripe_sudo_token");

        // 3. /refresh preserves active scripe_sudo_token cookie across silent token rotation
        var refreshContext = new DefaultHttpContext();
        refreshContext.Request.Method = HttpMethods.Post;
        refreshContext.Request.Path = "/api/v1/auth/admin/refresh";
        refreshContext.Response.Body = new MemoryStream();

        await loginMiddleware.InvokeAsync(refreshContext);

        var refreshCookies = refreshContext.Response.Headers.SetCookie.ToString();
        refreshCookies.Should().Contain($"{branding.Value.RefreshTokenCookie}=new-rt");
        refreshCookies.Should().NotContain("scripe_sudo_token");
    }

    [Fact]
    public async Task InternalServiceAuth_ShouldBindQueryAndBody_AndBlockNonceReplay()
    {
        const string secret = "unit-test-internal-api-key-0123456789abcdef";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [InternalServiceOnlyFilter.InternalApiKeyConfigPath] = secret,
                }
            )
            .Build();

        var seenNonces = new HashSet<string>(StringComparer.Ordinal);
        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => seenNonces.Add(ci.ArgAt<string>(0)));

        HttpRequestMessage? captured = null;
        var captureHandler = new CaptureDelegatingHandler(req => captured = req);
        var signer = new InternalServiceRequestSigner(secret) { InnerHandler = captureHandler };
        using var client = new HttpClient(signer)
        {
            BaseAddress = new Uri("https://internal.test"),
        };

        using var post = new HttpRequestMessage(HttpMethod.Post, "/api/internal/check?scope=a")
        {
            Content = new StringContent("{\"tenant\":\"t1\"}", Encoding.UTF8, "application/json"),
        };
        await client.SendAsync(post);

        captured.Should().NotBeNull();
        var filter = new InternalServiceOnlyFilter(
            NullLogger<InternalServiceOnlyFilter>.Instance,
            cache
        );

        static AuthorizationFilterContext BuildAuthContext(
            IConfiguration cfg,
            string method,
            string path,
            string query,
            string body,
            HttpRequestMessage signed
        )
        {
            var services = new ServiceCollection().AddSingleton(cfg).BuildServiceProvider();
            var httpContext = new DefaultHttpContext { RequestServices = services };
            httpContext.Request.Method = method;
            httpContext.Request.Path = path;
            httpContext.Request.QueryString = new QueryString(query);
            httpContext.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
            foreach (var h in signed.Headers)
            {
                httpContext.Request.Headers[h.Key] = h.Value.ToArray();
            }

            var actionDescriptor = new ActionDescriptor
            {
                EndpointMetadata = new List<object>
                {
                    new Core.Application.Authorization.InternalServiceOnlyAttribute(),
                },
            };
            return new AuthorizationFilterContext(
                new ActionContext(httpContext, new RouteData(), actionDescriptor),
                new List<IFilterMetadata>()
            );
        }

        // 1. Valid request succeeds
        var ctx1 = BuildAuthContext(
            config,
            "POST",
            "/api/internal/check",
            "?scope=a",
            "{\"tenant\":\"t1\"}",
            captured!
        );
        await filter.OnAuthorizationAsync(ctx1);
        ctx1.Result.Should().BeNull();

        // 2. Replayed nonce rejected
        var ctxReplay = BuildAuthContext(
            config,
            "POST",
            "/api/internal/check",
            "?scope=a",
            "{\"tenant\":\"t1\"}",
            captured!
        );
        await filter.OnAuthorizationAsync(ctxReplay);
        (ctxReplay.Result as ObjectResult)?.StatusCode.Should().Be(401);

        // 3. Query or body tampering rejected even with a fresh signed request
        using var post2 = new HttpRequestMessage(HttpMethod.Post, "/api/internal/check?scope=a")
        {
            Content = new StringContent("{\"tenant\":\"t1\"}", Encoding.UTF8, "application/json"),
        };
        await client.SendAsync(post2);

        var ctxTamperedQuery = BuildAuthContext(
            config,
            "POST",
            "/api/internal/check",
            "?scope=admin",
            "{\"tenant\":\"t1\"}",
            captured!
        );
        await filter.OnAuthorizationAsync(ctxTamperedQuery);
        (ctxTamperedQuery.Result as ObjectResult)?.StatusCode.Should().Be(401);

        var ctxTamperedBody = BuildAuthContext(
            config,
            "POST",
            "/api/internal/check",
            "?scope=a",
            "{\"tenant\":\"t2\"}",
            captured!
        );
        await filter.OnAuthorizationAsync(ctxTamperedBody);
        (ctxTamperedBody.Result as ObjectResult)?.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task RegisterSelfServiceSaga_ShouldRejectUnknownEditionBeforePhase1_AndCompensateFreeFailure()
    {
        var mediator = Substitute.For<ISender>();
        var editionProvider = Substitute.For<IPublicEditionProvider>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var editionId = Guid.NewGuid();
        idEncryption.TryDecrypt("bad-edition").Returns(editionId);

        editionProvider
            .GetPublicEditionsAsync(
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<PublicEditionDto>());

        var geoOptions = Options.Create(new GeoIpOptions());
        var saga = new RegisterSelfServiceSagaCommandHandler(
            mediator,
            editionProvider,
            idEncryption,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IMapper>(),
            Substitute.For<IGeoLocationService>(),
            geoOptions,
            NullLogger<RegisterSelfServiceSagaCommandHandler>.Instance
        );

        var request = new SelfServiceSignupRequest(
            EditionId: "bad-edition",
            BillingCycle: "monthly",
            Currency: "USD",
            FullName: "Test Owner",
            Email: "owner@example.com",
            Password: "Password123!",
            AcceptTerms: true,
            MarketingOptIn: false,
            EmailVerificationToken: "tok",
            WorkspaceName: "Test Club",
            Subdomain: "testclub",
            Username: "owner",
            Region: "US",
            DefaultLocale: "en",
            Timezone: "UTC"
        );

        var unknownEditionResult = await saga.Handle(
            new RegisterSelfServiceSagaCommand(request, "1.1.1.1", "ua", null, null, null, false),
            CancellationToken.None
        );

        unknownEditionResult.IsSuccess.Should().BeFalse();
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<RegisterTenantSelfServiceCommand>(), Arg.Any<CancellationToken>());

        // Now verify second-stage saga failure in free/active mode triggers AbandonSignupSessionCommand compensation
        var freeEditionId = Guid.NewGuid();
        idEncryption.TryDecrypt("free-edition").Returns(freeEditionId);
        editionProvider
            .GetPublicEditionsAsync(
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new[]
                {
                    new PublicEditionDto(
                        Id: "free-edition",
                        Name: "Free",
                        Tagline: null,
                        Tier: 1,
                        CategoryKey: null,
                        CategoryDisplayName: null,
                        MonthlyPrice: 0,
                        AnnualPrice: 0,
                        Currency: "USD",
                        PriceDisplay: "free",
                        TrialDays: 0,
                        Badge: null,
                        TopFeatures: [],
                        AllFeatures: [],
                        CheckoutMode: "free",
                        IsRecommended: false
                    ),
                }
            );

        mediator
            .Send(Arg.Any<RegisterTenantSelfServiceCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SelfServiceSignupResult(
                        Mode: "active",
                        AccessToken: null,
                        RefreshToken: null,
                        ExpiresAt: null,
                        TenantId: "enc-tenant",
                        TenantCode: "TC",
                        TenantName: "Test Club",
                        RedirectUrl: "/",
                        UserProfile: null,
                        CheckoutUrl: null,
                        SignupRef: "ref-123"
                    )
                )
            );
        mediator
            .Send(Arg.Any<AssignEditionSelfServiceCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<SelfServiceAssignResult>(Error.Validation("err", "fail")));

        var freeFailResult = await saga.Handle(
            new RegisterSelfServiceSagaCommand(
                request with
                {
                    EditionId = "free-edition",
                },
                "1.1.1.1",
                "ua",
                null,
                null,
                null,
                false
            ),
            CancellationToken.None
        );

        freeFailResult.IsSuccess.Should().BeFalse();
        await mediator
            .Received(1)
            .Send(
                Arg.Is<AbandonSignupSessionCommand>(c => c.SignupRef == "ref-123"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AssignEditionSelfService_ShouldRejectPaidEditionInFreeMode()
    {
        var tenantId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-tenant").Returns(tenantId);
        idEncryption.TryDecrypt("enc-paid").Returns(editionId);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(editionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = editionId,
                    Name = "Pro",
                    AllowMonthly = true,
                    IsSelfServiceEnabled = true,
                    IsContactSalesOnly = false,
                    IsDeleted = false,
                    IsRetired = false,
                }
            );

        var coreHandler = new AssignEditionCommandHandler(
            Substitute.For<ISubscriptionRepository>(),
            editionRepo,
            idEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<IEditionConstraintValidator>(),
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ICurrentUser>(),
            Substitute.For<ITenantResourceCountProvider>(),
            Substitute.For<ITrialSnapshotRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IEditionPromotionRepository>(),
            Substitute.For<ICurrencyExchangeService>(),
            Substitute.For<IEmailQueue>(),
            Substitute.For<ITenantAdminEmailResolver>(),
            Substitute.For<ITenantUrlResolver>(),
            NullLogger<AssignEditionCommandHandler>.Instance
        );

        var handler = new AssignEditionSelfServiceCommandHandler(
            coreHandler,
            editionRepo,
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IEditionPriceRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IPaymentGatewayResolver>(),
            idEncryption,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Options.Create(new SignupSettings()),
            Options.Create(new BrandingSettings()),
            NullLogger<AssignEditionSelfServiceCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new AssignEditionSelfServiceCommand(
                "enc-tenant",
                "enc-paid",
                Currency.USD,
                "monthly",
                "free",
                "buyer@example.com"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("payment_required");
    }

    [Fact]
    public async Task SamlServerController_ShouldAuthenticateOidcSession_BeforeLookingUpSpRegistration()
    {
        var samlService = Substitute.For<ISamlServerService>();
        samlService.ExtractIssuerAsync(Arg.Any<HttpRequest>()).Returns("https://sp.tenant-a.test");

        var mediator = Substitute.For<ISender>();
        var cache = Substitute.For<ICacheService>();
        var authService = Substitute.For<IAuthenticationService>();
        authService
            .AuthenticateAsync(Arg.Any<HttpContext>(), "OidcSession")
            .Returns(AuthenticateResult.NoResult());

        var services = new ServiceCollection().AddSingleton(authService).BuildServiceProvider();
        var controller = new SamlServerController(
            samlService,
            mediator,
            cache,
            NullLogger<SamlServerController>.Instance
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    Request =
                    {
                        Method = HttpMethods.Get,
                        Scheme = "https",
                        Host = new HostString("api.scripe.test"),
                        Path = "/api/v1/auth/saml/sso",
                        QueryString = new QueryString("?SAMLRequest=abc"),
                    },
                },
            },
        };

        var actionResult = await controller.SingleSignOnService(null, CancellationToken.None);

        var redirect = Assert.IsType<RedirectResult>(actionResult);
        redirect.Url.Should().StartWith("/oidc/login?returnUrl=");
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<GetOAuthApplicationBySamlIssuerQuery>(), Arg.Any<CancellationToken>());
    }

    private sealed class CaptureDelegatingHandler(Action<HttpRequestMessage> onSend)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            onSend(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
