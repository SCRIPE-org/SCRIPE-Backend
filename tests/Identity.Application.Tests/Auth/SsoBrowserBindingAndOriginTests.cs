using System.Collections.Concurrent;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.User;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security regression tests for first-party SSO browser-binding (<c>ASVS V10.2.2</c>),
/// <c>ApiTxNonceHash</c> verification &amp; legacy POST replay rejection, hybrid 2FA / workspace
/// <c>BrowserBindingHash</c> propagation, mandatory caller <c>Origin</c> on handoff redemption, and
/// fail-closed <see cref="ITenantDomainRepository"/> enforcement.
/// </summary>
public sealed class SsoBrowserBindingAndOriginTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        loc.Entity(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        loc.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.ArgAt<string>(0)}");
        return loc;
    }

    private static IIdEncryptionService CreateIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.ArgAt<string>(0), out var g) ? g : null);
        enc.DecryptString(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        return enc;
    }

    private static ICacheService CreateAtomicCache()
    {
        var inner = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );
        var keys = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        var spy = Substitute.For<ICacheService>();
        spy.SetAsync(
                Arg.Any<string>(),
                Arg.Any<object>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var k = ci.ArgAt<string>(0);
                var v = ci.ArgAt<object>(1);
                keys[k] = v;
                return inner.SetAsync(k, v, ci.ArgAt<TimeSpan?>(2), ci.ArgAt<CancellationToken>(3));
            });
        spy.GetAsync<ExternalAuthStateTicket>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                inner.GetAsync<ExternalAuthStateTicket>(
                    ci.ArgAt<string>(0),
                    ci.ArgAt<CancellationToken>(1)
                )
            );
        spy.GetAsync<ExternalAuthHandoffTicket>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                inner.GetAsync<ExternalAuthHandoffTicket>(
                    ci.ArgAt<string>(0),
                    ci.ArgAt<CancellationToken>(1)
                )
            );
        spy.GetAsync<TwoFactorPendingTicket>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                inner.GetAsync<TwoFactorPendingTicket>(
                    ci.ArgAt<string>(0),
                    ci.ArgAt<CancellationToken>(1)
                )
            );
        spy.GetAsync<SsoTempLoginData>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                inner.GetAsync<SsoTempLoginData>(
                    ci.ArgAt<string>(0),
                    ci.ArgAt<CancellationToken>(1)
                )
            );
        spy.TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<object>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var k = ci.ArgAt<string>(0);
                var v = ci.ArgAt<object>(1);
                var ok = keys.TryAdd(k, v);
                if (ok)
                    _ = inner.SetAsync(
                        k,
                        v,
                        ci.ArgAt<TimeSpan?>(2),
                        ci.ArgAt<CancellationToken>(3)
                    );
                return Task.FromResult(ok);
            });
        spy.RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var k = ci.ArgAt<string>(0);
                keys.TryRemove(k, out _);
                return inner.RemoveAsync(k, ci.ArgAt<CancellationToken>(1));
            });
        return spy;
    }

    [Fact]
    public async Task OidcClientService_ApiTxNonceHash_BlocksLegacyPostReplay_AndMismatchConsumesState()
    {
        var tenantId = Guid.NewGuid();
        var idp = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "GitHub",
            Slug = "github",
            Protocol = "oauth2",
            AuthorizationEndpoint = "https://github.com/login/oauth/authorize",
            TokenEndpoint = "https://github.com/login/oauth/access_token",
            UserInformationEndpoint = "https://api.github.com/user",
            ClientId = "cid",
            ClientSecretEncrypted = "sec",
            IsActive = true,
            EnabledForAdmins = true,
        };
        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(idp.Id, Arg.Any<CancellationToken>()).Returns(idp);
        var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
        redirectVal.IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Saml:SpBaseUrl"] = "https://api.scripe.org" }
            )
            .Build();
        var svc = new OidcClientService(
            idpRepo,
            new HttpClient(),
            CreateIdEncryption(),
            new ExternalAuthStateStore(CreateAtomicCache()),
            redirectVal,
            NullLogger<OidcClientService>.Instance,
            new IdpConnectionProbeOptions(true),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableCentralOidcGetCallback = true }
            ),
            configuration: config
        );

        var bindingHash = ExternalAuthTokenHash.HashBase64Url(ExternalAuthTokenHash.NewToken());
        var txNonce = ExternalAuthTokenHash.NewToken();
        var ctx = new ExternalLoginInitiationContext(
            "https://portal.club.com",
            "/",
            null,
            null,
            false,
            null,
            bindingHash,
            ExternalAuthTokenHash.HashBase64Url(txNonce)
        );

        var ch1 = await svc.CreateChallengeWithContextAsync(
            idp.Id,
            "https://api.scripe.org/api/v1/auth/oidc/callback",
            ctx
        );
        var postReplay = async () =>
            await svc.HandleCallbackAsync(
                idp.Id,
                "code",
                ch1.State,
                "https://api.scripe.org/api/v1/auth/oidc/callback"
            );
        var postEx = (await postReplay.Should().ThrowAsync<InvalidOperationException>()).Which;
        postEx.Data["ErrorCode"].Should().Be("SSO_CSRF_FAILED");

        var ch2 = await svc.CreateChallengeWithContextAsync(
            idp.Id,
            "https://api.scripe.org/api/v1/auth/oidc/callback",
            ctx
        );
        var badCookie = async () =>
            await svc.HandleCentralCallbackAsync("code", ch2.State, "wrong-tx-nonce");
        var centralEx = (await badCookie.Should().ThrowAsync<InvalidOperationException>()).Which;
        centralEx.Data["ErrorCode"].Should().Be("SSO_CSRF_FAILED");
        var secondAttempt = async () =>
            await svc.HandleCentralCallbackAsync("code", ch2.State, txNonce);
        await secondAttempt.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ProcessOidcCallback_MapsCsrfError_AndPreservesBrowserBindingAcrossWorkspaceAnd2FA()
    {
        var cache = CreateAtomicCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var handoffStore = new ExternalAuthHandoffStore(cache, clock);
        var twoFactorTickets = new TwoFactorPendingTicketService(cache);
        var idEnc = CreateIdEncryption();
        var oidcClient = Substitute.For<IOidcClientService>();
        var idpId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            Email = "a@club.com",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "club",
                Name = "Club",
                IsActive = true,
            },
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetByIdIgnoreFiltersAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        var extRepo = Substitute.For<IExternalLoginRepository>();
        var sessions = Substitute.For<IExternalAdminSessionService>();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var clubDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = "portal.club.com",
            IsVerified = true,
            IsActive = true,
            Tenant = admin.Tenant,
        };
        domainRepo
            .GetActiveVerifiedByDomainAsync("club.com", Arg.Any<CancellationToken>())
            .Returns(clubDomain);
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.club.com", Arg.Any<CancellationToken>())
            .Returns(clubDomain);
        extRepo
            .GetByAdminAndIdentityProviderAsync(
                admin.Id,
                idpId,
                "google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = admin.Id,
                    IdentityProviderId = idpId,
                    ProviderName = "google",
                    ProviderKey = "sub-ws",
                }
            );

        var cbHandler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            extRepo,
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            sessions,
            Substitute.For<IIdentityUnitOfWork>(),
            idEnc,
            cache,
            CreateLocalizer(),
            domainRepo,
            twoFactorTickets
        );

        var csrfEx = new InvalidOperationException("CSRF verification failed.");
        csrfEx.Data["ErrorCode"] = "SSO_CSRF_FAILED";
        oidcClient
            .HandleCentralCallbackAsync("c-bad", "s-bad", Arg.Any<CancellationToken>())
            .Returns<OidcUserInfo>(_ => throw csrfEx);
        var csrfRes = await cbHandler.Handle(
            new ProcessOidcCallbackCommand(
                "",
                "c-bad",
                null,
                "s-bad",
                "",
                null,
                CentralStateOnly: true
            ),
            CancellationToken.None
        );
        csrfRes.IsFailure.Should().BeTrue();
        csrfRes.Error.Code.Should().Be("SSO_CSRF_FAILED");

        // Workspace selection stores BrowserBindingHash in SsoTempLoginData and forwards it into handoff ticket.
        var bindingNonce = ExternalAuthTokenHash.NewToken();
        var bindingHash = ExternalAuthTokenHash.HashBase64Url(bindingNonce);
        var otherAdmin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            Email = "a@club.com",
            TenantId = null,
            IsActive = true,
            IsAccountActivated = true,
        };
        extRepo
            .ListByIdentityProviderAndKeyAsync(idpId, "sub-ws", Arg.Any<CancellationToken>())
            .Returns([
                new ExternalLogin { Id = Guid.NewGuid(), UserId = admin.Id },
                new ExternalLogin { Id = Guid.NewGuid(), UserId = otherAdmin.Id },
            ]);
        adminRepo
            .GetByIdsWithTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([admin, otherAdmin]);
        adminRepo.GetByIdAsync(otherAdmin.Id, Arg.Any<CancellationToken>()).Returns(otherAdmin);
        adminRepo
            .GetByIdIgnoreFiltersAsync(otherAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(otherAdmin);
        oidcClient
            .HandleCentralCallbackAsync("c-ws", "s-ws", "tx-ok", Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    IdentityProviderId = idpId,
                    ProviderName = "google",
                    Subject = "sub-ws",
                    Email = "a@club.com",
                    EmailVerified = true,
                    EnabledForAdmins = true,
                    ReturnOrigin = "https://portal.club.com",
                    ReturnPath = "/dash",
                    BrowserBindingHash = bindingHash,
                }
            );
        var wsRes = await cbHandler.Handle(
            new ProcessOidcCallbackCommand(
                "",
                "c-ws",
                null,
                "s-ws",
                "",
                null,
                CentralStateOnly: true,
                PresentedApiTxNonce: "tx-ok"
            ),
            CancellationToken.None
        );
        wsRes.IsSuccess.Should().BeTrue();
        wsRes.Value.RequiresWorkspaceSelection.Should().BeTrue();
        wsRes.Value.BrowserBindingHash.Should().Be(bindingHash);

        var temp = await cache.GetAsync<SsoTempLoginData>(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash(wsRes.Value.Token!)}"
        );
        temp!.BrowserBindingHash.Should().Be(bindingHash);

        sessions
            .CompleteLoginAsync(
                admin.Id,
                "oidc",
                false,
                false,
                false,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalAdminLoginOutcome(
                    false,
                    null,
                    "jwt-ws",
                    "rt-ws",
                    DateTime.UtcNow.AddMinutes(10),
                    false,
                    false,
                    "Active",
                    null,
                    null
                )
            );
        var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
        redirectVal
            .IsAllowedAsync("https://portal.club.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var wsComplete = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            idEnc,
            adminRepo,
            extRepo,
            sessions,
            CreateLocalizer(),
            tenantDomainRepository: domainRepo,
            handoffStore: handoffStore,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            redirectUriValidator: redirectVal,
            twoFactorTickets: twoFactorTickets
        );
        var finalWs = await wsComplete.Handle(
            new CompleteOidcWorkspaceSelectionCommand(
                wsRes.Value.Token!,
                idEnc.Encrypt(tenantId),
                null
            ),
            CancellationToken.None
        );
        finalWs.IsSuccess.Should().BeTrue();
        finalWs.Value.HandoffCode.Should().NotBeNullOrEmpty();

        var redeemHandler = new RedeemExternalAuthHandoffCommandHandler(
            handoffStore,
            Substitute.For<ICurrentUser>(),
            idEnc,
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer()
        );
        (
            await redeemHandler.Handle(
                new RedeemExternalAuthHandoffCommand(
                    finalWs.Value.HandoffCode!,
                    finalWs.Value.HandoffState!,
                    "https://portal.club.com",
                    bindingNonce
                ),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // Null ReturnOrigin on BrowserBindingHash-bound unified workspace selection must fail closed (never emit raw tokens).
        var noOriginTok = "tok-ws-no-origin";
        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash(noOriginTok)}",
            new SsoTempLoginData
            {
                IdentityProviderId = idpId,
                ProviderId = idEnc.Encrypt(idpId),
                ProviderName = "google",
                ProviderKey = "sub-ws",
                Email = "a@club.com",
                AdminIds = [admin.Id],
                Protocol = "oidc",
                ReturnOrigin = null,
                BrowserBindingHash = bindingHash,
            },
            TimeSpan.FromMinutes(5)
        );
        var missingOriginWs = await wsComplete.Handle(
            new CompleteOidcWorkspaceSelectionCommand(noOriginTok, idEnc.Encrypt(tenantId), null),
            CancellationToken.None
        );
        missingOriginWs.IsFailure.Should().BeTrue();
        missingOriginWs.Error.Code.Should().Be("SSO_LOGIN_CSRF_MISMATCH");
    }

    [Fact]
    public async Task RedeemHandoff_And_AutoLinkDomains_EnforceOriginBindingAndFailClosedDomains()
    {
        var cache = CreateAtomicCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var handoffStore = new ExternalAuthHandoffStore(cache, clock);
        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );
        var handler = new RedeemExternalAuthHandoffCommandHandler(
            handoffStore,
            Substitute.For<ICurrentUser>(),
            CreateIdEncryption(),
            opts,
            CreateLocalizer()
        );

        var nonce = ExternalAuthTokenHash.NewToken();
        var ticket = new ExternalAuthHandoffTicket
        {
            State = "st-1",
            Protocol = "saml",
            Purpose = ExternalAuthPurposes.Login,
            PrincipalType = "user",
            ReturnOrigin = "https://portal.club.com",
            AccessToken = "jwt",
            BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(nonce),
        };

        var hMissingOrigin = await handoffStore.CreateAsync(ticket);
        (
            await handler.Handle(
                new RedeemExternalAuthHandoffCommand(
                    hMissingOrigin.Code,
                    hMissingOrigin.State,
                    null,
                    nonce
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be("MISSING_CALLER_ORIGIN");

        var hWrongBinding = await handoffStore.CreateAsync(ticket);
        (
            await handler.Handle(
                new RedeemExternalAuthHandoffCommand(
                    hWrongBinding.Code,
                    hWrongBinding.State,
                    "https://portal.club.com",
                    "wrong-nonce"
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be("SSO_LOGIN_CSRF_MISMATCH");

        var hCont = await handoffStore.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = "st-2",
                Protocol = "saml",
                Purpose = ExternalAuthPurposes.Login,
                PrincipalType = "user",
                ReturnOrigin = "https://portal.club.com",
                RequiresWorkspaceSelection = true,
                WorkspaceSelectionToken = "ws-tok",
                BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(nonce),
            }
        );
        (
            await handler.Handle(
                new RedeemExternalAuthHandoffCommand(hCont.Code, hCont.State, null, null),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // Fail-closed _tenantDomainRepository when domain list returns unverified/null or repo null.
        var idpId = Guid.NewGuid();
        var clubId = Guid.NewGuid();
        var oidcClient = Substitute.For<IOidcClientService>();
        oidcClient
            .HandleCallbackAsync(idpId, "c", "s", "https://cb", Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    IdentityProviderId = idpId,
                    ProviderName = "google",
                    Subject = "sub-none",
                    Email = "u@club.org",
                    EmailVerified = true,
                    EnabledForAdmins = true,
                }
            );
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .FindByEmailAcrossTenantsAsync("u@club.org", Arg.Any<CancellationToken>())
            .Returns([
                new AdminEntity
                {
                    Id = Guid.NewGuid(),
                    Email = "u@club.org",
                    TenantId = clubId,
                    IsActive = true,
                    IsAccountActivated = true,
                },
            ]);
        var extRepo = Substitute.For<IExternalLoginRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(clubId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = clubId,
                    Code = "club",
                    Name = "Club",
                    IsActive = true,
                }
            );

        var cbNoDomains = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            extRepo,
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IExternalAdminSessionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            CreateIdEncryption(),
            cache,
            CreateLocalizer(),
            tenantDomainRepository: null!,
            tenantRepository: tenantRepo
        );
        var noLink = await cbNoDomains.Handle(
            new ProcessOidcCallbackCommand(idpId.ToString("D"), "c", null, "s", "https://cb", null),
            CancellationToken.None
        );
        noLink.IsSuccess.Should().BeTrue();
        noLink.Value.NoLinkedAccount.Should().BeTrue();
        await extRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }
}
