using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Controller-layer tests for central federation hardening (#256, #266, #270):
/// - Cross-tenant <c>TenantDomain</c> ownership guard before OIDC/SAML handoff redirect (#256 #3).
/// - Safe <c>ReturnOrigin</c> preservation and error mapping on post-ticket OIDC failures (#266 #5).
/// - Federated 2FA origin binding and deferred link payload emission on handoff tickets (#256 #4, #270 #1).
/// - Caller <c>Origin</c> propagation in <see cref="SsoHandoffController"/> (#256 #5).
/// </summary>
public sealed class CentralCallbackOriginAndLinkTests
{
    private const string AuthBase = "https://auth.scripe.org";

    private static IExternalAuthHandoffStore CreateStubHandoffStore(
        Action<ExternalAuthHandoffTicket>? capture = null
    )
    {
        var store = Substitute.For<IExternalAuthHandoffStore>();
        store
            .CreateAsync(
                Arg.Do<ExternalAuthHandoffTicket>(t => capture?.Invoke(t)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new IssuedHandoffHandle("h-code", "h-state", DateTime.UtcNow.AddSeconds(120)));
        return store;
    }

    [Fact]
    public async Task OidcCallbackGet_BlocksCrossTenantCustomDomainRedirect_AndPreservesFailureOrigin()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var stateStore = Substitute.For<IExternalAuthStateStore>();
        stateStore
            .ConsumeFallbackOriginAsync("s-err", Arg.Any<CancellationToken>())
            .Returns("https://portal.cluba.com");

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.clubb.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB,
                    Domain = "portal.clubb.com",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = new Tenant
                    {
                        Id = tenantB,
                        Code = "clubb",
                        Name = "Club B",
                        IsActive = true,
                    },
                }
            );

        var mediator = Substitute.For<ISender>();
        var opts = MsOptions.Create(
            new CentralFederationOptions
            {
                Enabled = true,
                EnableCentralOidcGetCallback = true,
                EnableUnifiedHandoffTicket = true,
            }
        );
        var tenancy = MsOptions.Create(
            new TenancySettings
            {
                AuthBaseUrl = AuthBase,
                FrontendBaseUrl = "https://admin.scripe.org",
            }
        );
        var handoffStore = CreateStubHandoffStore();
        var ctrl = new OidcClientController(
            mediator,
            opts,
            tenancy,
            stateStore,
            handoffStore,
            redirectValidator,
            tenantOriginOwnershipValidator: new TenantOriginOwnershipValidator(domainRepo)
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // 1. Cross-tenant custom domain redirect is blocked before handoff creation
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcAuthResult(
                        RequiresWorkspaceSelection: false,
                        AccessToken: "jwt-a",
                        RefreshToken: "ref-a",
                        ReturnOrigin: "https://portal.clubb.com",
                        TargetTenantId: tenantA,
                        TargetTenantCode: "cluba"
                    )
                )
            );
        var blocked = (
            await ctrl.CallbackGet("code", "s-cross", null, null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        blocked
            .Url.Should()
            .StartWith($"{AuthBase}/sso/callback?error_code=cross_tenant_origin_forbidden");
        await handoffStore.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);

        // 2. Post-ticket callback failure preserves custom-domain ReturnOrigin & maps SSO_SUBJECT_MISMATCH
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<OidcAuthResult>(
                    Error.Unauthorized("SSO_SUBJECT_MISMATCH", "mismatch")
                )
            );
        var errRedirect = (
            await ctrl.CallbackGet("code", "s-err", null, null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        errRedirect
            .Url.Should()
            .Be(
                "https://portal.cluba.com/sso/callback?error_code=sso_subject_mismatch&state=s-err"
            );
    }

    [Fact]
    public async Task OidcCallbackGet_RoutesHybrid2FA_AndEmitsDeferredPendingLinkTicket()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();
        ExternalAuthHandoffTicket? captured = null;

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var mediator = Substitute.For<ISender>();
        var opts = MsOptions.Create(
            new CentralFederationOptions
            {
                Enabled = true,
                EnableCentralOidcGetCallback = true,
                EnableUnifiedHandoffTicket = true,
            }
        );
        var tenancy = MsOptions.Create(new TenancySettings { AuthBaseUrl = AuthBase });
        var ctrl = new OidcClientController(
            mediator,
            opts,
            tenancy,
            Substitute.For<IExternalAuthStateStore>(),
            CreateStubHandoffStore(t => captured = t),
            redirectValidator
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // Requires2FA -> routes via central /sso/continue while keeping destination ReturnOrigin
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcAuthResult(
                        RequiresWorkspaceSelection: false,
                        Type: "user",
                        Requires2FA: true,
                        TwoFactorPendingToken: "2fa-tok",
                        ReturnOrigin: "https://cluba.admin.scripe.org",
                        ReturnPath: "/billing",
                        TargetTenantId: tenantId,
                        TargetTenantCode: "cluba"
                    )
                )
            );
        var mfaRedirect = (await ctrl.CallbackGet("c", "s1", null, null, CancellationToken.None))
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        mfaRedirect.Url.Should().StartWith($"{AuthBase}/sso/continue?code=");
        captured!.ReturnOrigin.Should().Be("https://cluba.admin.scripe.org");

        // DeferExternalLinkCommit -> handoff ticket carries PendingExternalLink
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcAuthResult(
                        RequiresWorkspaceSelection: false,
                        Type: "user",
                        Linked: true,
                        ProviderName: "google",
                        ProviderKey: "sub-link",
                        Email: "a@cluba.com",
                        ReturnOrigin: "https://cluba.admin.scripe.org",
                        TargetTenantId: tenantId,
                        TargetTenantCode: "cluba",
                        ExpectedLinkAdminId: adminId,
                        DeferExternalLinkCommit: true,
                        RawIdentityProviderId: idpId
                    )
                )
            );
        (await ctrl.CallbackGet("c", "s2", null, null, CancellationToken.None))
            .Should()
            .BeOfType<RedirectResult>();
        captured.Should().NotBeNull();
        captured!.PendingExternalLink.Should().NotBeNull();
        captured.PendingExternalLink!.AdminId.Should().Be(adminId);
        captured.PendingExternalLink.IdentityProviderId.Should().Be(idpId);
        captured.PendingExternalLink.ProviderKey.Should().Be("sub-link");
    }

    [Fact]
    public async Task SamlAcs_BlocksCrossTenantDomain_AndSsoHandoffControllerForwardsCallerOrigin()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var samlClient = Substitute.For<ISamlClientService>();
        var mediator = Substitute.For<ISender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver.GetPlatformUrl(string.Empty).Returns(AuthBase);
        var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
        redirectVal.IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.clubb.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantB,
                    Domain = "portal.clubb.com",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = new Tenant
                    {
                        Id = tenantB,
                        Code = "clubb",
                        Name = "Club B",
                        IsActive = true,
                    },
                }
            );

        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = providerId,
            Purpose = ExternalAuthPurposes.Login,
            ReturnOrigin = "https://portal.clubb.com",
            TargetTenantId = tenantA,
            TargetTenantCode = "cluba",
        };
        samlClient
            .ValidateAssertionAsync(
                providerId,
                Arg.Any<HttpRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                SamlAssertionResult.Success(
                    new ClaimsPrincipal(
                        new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "sub-1")])
                    ),
                    ticket,
                    true,
                    null,
                    "https://portal.clubb.com"
                )
            );
        mediator
            .Send(Arg.Any<AuthenticateExternalSamlUserCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SamlAuthResult(
                        "jwt",
                        "ref",
                        "admin",
                        "Active",
                        null,
                        null,
                        TargetTenantId: tenantA,
                        TargetTenantCode: "cluba"
                    )
                )
            );

        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );
        var handoffStore = CreateStubHandoffStore();
        var samlCtrl = new SamlClientController(
            samlClient,
            mediator,
            Substitute.For<ICacheService>(),
            Substitute.For<ILocalizer>(),
            urlResolver,
            redirectVal,
            NullLogger<SamlClientController>.Instance,
            handoffStore,
            opts,
            MsOptions.Create(new TenancySettings { AuthBaseUrl = AuthBase }),
            new TenantOriginOwnershipValidator(domainRepo)
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var acsResult = (
            await samlCtrl.AssertionConsumerService(providerId, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        acsResult
            .Url.Should()
            .StartWith($"{AuthBase}/sso/callback?error_code=cross_tenant_origin_forbidden");
        await handoffStore.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);

        // SsoHandoffController forwards caller Origin header
        RedeemExternalAuthHandoffCommand? sent = null;
        mediator
            .Send(
                Arg.Do<RedeemExternalAuthHandoffCommand>(c => sent = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Forbidden("CROSS_TENANT_ORIGIN_FORBIDDEN", "denied")
                )
            );
        var handoffCtrl = new SsoHandoffController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        handoffCtrl.HttpContext.Request.Headers.Origin = "https://portal.cluba.com";
        await handoffCtrl.RedeemHandoff(
            new RedeemExternalAuthHandoffRequest("c", "s"),
            CancellationToken.None
        );
        sent.Should().NotBeNull();
        sent!.RequestOrigin.Should().Be("https://portal.cluba.com");

        // Legacy POST /oidc/callback marks RequireAuthenticatedLinkCaller=true with caller ClaimTypes.NameIdentifier (#308 #2)
        ProcessOidcCallbackCommand? sentOidc = null;
        var postMediator = Substitute.For<ISender>();
        postMediator
            .Send(
                Arg.Do<ProcessOidcCallbackCommand>(c => sentOidc = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<OidcAuthResult>(Error.Forbidden(ErrorCodes.Forbidden, "forbidden"))
            );
        var oidcCtrl = new OidcClientController(postMediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        await oidcCtrl.Callback(
            new OidcCallbackRequest(
                "enc-idp",
                "code-1",
                null,
                "state-1",
                "https://app.scripe.org/cb"
            ),
            CancellationToken.None
        );
        sentOidc.Should().NotBeNull();
        sentOidc!.RequireAuthenticatedLinkCaller.Should().BeTrue();
        sentOidc.AuthenticatedCallerId.Should().BeNull();

        var callerGuid = Guid.NewGuid();
        oidcCtrl.ControllerContext.HttpContext.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, callerGuid.ToString())],
                "Bearer"
            )
        );
        await oidcCtrl.Callback(
            new OidcCallbackRequest(
                "enc-idp",
                "code-2",
                null,
                "state-2",
                "https://app.scripe.org/cb"
            ),
            CancellationToken.None
        );
        sentOidc!.RequireAuthenticatedLinkCaller.Should().BeTrue();
        sentOidc.AuthenticatedCallerId.Should().Be(callerGuid);
    }
}
