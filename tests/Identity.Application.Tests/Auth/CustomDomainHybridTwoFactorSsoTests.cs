using System.Collections.Concurrent;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// End-to-end application-layer tests for Custom-Domain + Hybrid-2FA SSO (#227/#228):
/// - Workspace selection resolves central MFA before minting any cross-origin handoff ticket.
/// - User &amp; CustomerAccount post-MFA verification mints a single-use SHA-256 <see cref="ExternalAuthHandoffTicket"/>
///   and suppresses raw token leakage on the central auth origin.
/// - Tenant-domain ownership, untrusted return origins, open redirects, cross-tenant workspace subdomains,
///   and non-pending-ticket handoff requests fail closed without consuming the pending MFA ticket.
/// </summary>
public sealed class CustomDomainHybridTwoFactorSsoTests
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
        return enc;
    }

    private static ICacheService CreateAtomicCache()
    {
        var inner = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<MemoryCacheService>.Instance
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
                var added = keys.TryAdd(k, v);
                if (added)
                    _ = inner.SetAsync(
                        k,
                        v,
                        ci.ArgAt<TimeSpan?>(2),
                        ci.ArgAt<CancellationToken>(3)
                    );
                return Task.FromResult(added);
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

    private static (Tenant Tenant, TenantDomain Domain) CreateActiveTenantWithDomain(
        string code,
        string host
    )
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Code = code,
            Name = code.ToUpperInvariant(),
            IsActive = true,
            IsDeleted = false,
            IsSuspended = false,
        };
        var domain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = host,
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = tenant,
        };
        return (tenant, domain);
    }

    private static User Create2FaUser(Tenant tenant, string secret = "JBSWY3DPEHPK3PXP") =>
        new()
        {
            Id = Guid.NewGuid(),
            Username = $"operationalUser-{tenant.Code}",
            Email = $"operationalUser@{tenant.Code}.example.com",
            PasswordHash = "unused-for-sso",
            TenantId = tenant.Id,
            Tenant = tenant,
            IsActive = true,
            IsAccountActivated = true,
            IsDeleted = false,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = secret,
        };

    [Fact]
    public async Task CompleteWorkspaceSelection_WhenHybrid2FaRequired_DoesNotMintCrossOriginHandoffPrematurely()
    {
        var cache = CreateAtomicCache();
        var (clubA, domainA) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var operationalUser = Create2FaUser(clubA);
        var providerId = Guid.NewGuid();
        var rawToken = ExternalAuthTokenHash.NewToken();
        var tokenHash = ExternalAuthTokenHash.Hash(rawToken);

        await cache.SetAsync(
            $"auth:ext-ws-select:{tokenHash}",
            new SsoTempLoginData
            {
                IdentityProviderId = providerId,
                ProviderId = providerId.ToString("D"),
                ProviderName = "Google",
                ProviderKey = "sub-123",
                Email = operationalUser.Email,
                UserIds = [operationalUser.Id],
                Protocol = "oidc",
                TrustIdpMfa = false,
                MfaSatisfied = false,
                StaySignedIn = true,
                ReturnOrigin = "https://portal.cluba.com",
                ReturnPath = "/billing?tab=invoices",
                TargetTenantCode = clubA.Code,
            },
            TimeSpan.FromMinutes(5)
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdsWithTenantAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([operationalUser]);

        var extLoginRepo = Substitute.For<IExternalLoginRepository>();
        extLoginRepo
            .GetByUserAndIdentityProviderAsync(
                operationalUser.Id,
                providerId,
                "Google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = operationalUser.Id,
                    IdentityProviderId = providerId,
                    ProviderName = "Google",
                    ProviderKey = "sub-123",
                    Email = operationalUser.Email,
                }
            );

        var extSession = Substitute.For<IExternalUserSessionService>();
        extSession
            .CompleteLoginAsync(
                operationalUser.Id,
                "oidc",
                false,
                false,
                true,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalUserLoginOutcome(
                        Requires2FA: true,
                        TwoFactorPendingToken: "pending-mfa-token",
                        AccessToken: string.Empty,
                        RefreshToken: string.Empty,
                        ExpiresAt: DateTime.MinValue,
                        MustChangePassword: false,
                        StaySignedIn: true,
                        SubscriptionStatus: null,
                        GracePhase: null,
                        EditionName: null
                    )
                )
            );

        var handoffStore = Substitute.For<IExternalAuthHandoffStore>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(domainA);

        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            CreateIdEncryption(),
            userRepo,
            extLoginRepo,
            extSession,
            CreateLocalizer(),
            domainRepo,
            unitOfWork: null,
            handoffStore: handoffStore,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            redirectUriValidator: redirectValidator
        );

        var result = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand(
                rawToken,
                clubA.Id.ToString("D"),
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.TwoFactorPendingToken.Should().Be("pending-mfa-token");
        result.Value.Type.Should().Be("user");
        result.Value.ReturnOrigin.Should().Be("https://portal.cluba.com");
        result.Value.ReturnPath.Should().Be("/billing?tab=invoices");
        result.Value.HandoffCode.Should().BeNull();
        result.Value.HandoffState.Should().BeNull();
        await handoffStore
            .DidNotReceive()
            .CreateAsync(Arg.Any<ExternalAuthHandoffTicket>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteWorkspaceSelection_WhenSelectedWorkspaceDiffersFromCustomDomainOwner_SuppressesCrossTenantHandoff()
    {
        var cache = CreateAtomicCache();
        var (_, domainA) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var (clubB, _) = CreateActiveTenantWithDomain("clubb", "portal.clubb.com");
        var userB = Create2FaUser(clubB);
        userB.IsTwoFactorEnabled = false;
        var providerId = Guid.NewGuid();
        var rawToken = ExternalAuthTokenHash.NewToken();

        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash(rawToken)}",
            new SsoTempLoginData
            {
                IdentityProviderId = providerId,
                ProviderId = providerId.ToString("D"),
                ProviderName = "Google",
                ProviderKey = "sub-123",
                Email = userB.Email,
                UserIds = [userB.Id],
                Protocol = "oidc",
                StaySignedIn = true,
                ReturnOrigin = "https://portal.cluba.com",
                ReturnPath = "/dashboard",
            },
            TimeSpan.FromMinutes(5)
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdsWithTenantAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([userB]);
        var extLoginRepo = Substitute.For<IExternalLoginRepository>();
        extLoginRepo
            .GetByUserAndIdentityProviderAsync(
                userB.Id,
                providerId,
                "Google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = userB.Id,
                    IdentityProviderId = providerId,
                    ProviderName = "Google",
                    ProviderKey = "sub-123",
                    Email = userB.Email,
                }
            );
        var extSession = Substitute.For<IExternalUserSessionService>();
        extSession
            .CompleteLoginAsync(
                userB.Id,
                "oidc",
                false,
                false,
                true,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalUserLoginOutcome(
                        Requires2FA: false,
                        TwoFactorPendingToken: null,
                        AccessToken: "jwt-b",
                        RefreshToken: "refresh-b",
                        ExpiresAt: DateTime.UtcNow.AddMinutes(15),
                        MustChangePassword: false,
                        StaySignedIn: true,
                        SubscriptionStatus: "Active",
                        GracePhase: null,
                        EditionName: "Pro"
                    )
                )
            );

        var handoffStore = Substitute.For<IExternalAuthHandoffStore>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(domainA);

        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            CreateIdEncryption(),
            userRepo,
            extLoginRepo,
            extSession,
            CreateLocalizer(),
            domainRepo,
            unitOfWork: null,
            handoffStore: handoffStore,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            redirectUriValidator: redirectValidator
        );

        var result = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand(
                rawToken,
                clubB.Id.ToString("D"),
                "127.0.0.1"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        await handoffStore
            .DidNotReceive()
            .CreateAsync(Arg.Any<ExternalAuthHandoffTicket>(), Arg.Any<CancellationToken>());
        await extSession
            .DidNotReceiveWithAnyArgs()
            .CompleteLoginAsync(default, default!, default, default, default, default, default);
        (
            await cache.GetAsync<SsoTempLoginData>(
                $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash(rawToken)}"
            )
        )
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task Verify2FA_PendingSsoWithVerifiedCustomDomain_MintsSingleUseHandoffAndRedeemsBackToDestination()
    {
        var cache = CreateAtomicCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var handoffStore = new ExternalAuthHandoffStore(cache, clock);
        var pendingTickets = new TwoFactorPendingTicketService(cache);

        var (clubA, domainA) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var operationalUser = Create2FaUser(clubA);
        var pendingToken = await pendingTickets.IssueAsync(
            operationalUser.Id,
            "oidc",
            staySignedIn: true
        );
        var bindingNonce = ExternalAuthTokenHash.NewToken();
        await pendingTickets.BindReturnContextAsync(
            pendingToken,
            "https://portal.cluba.com",
            "/billing?tab=invoices",
            ExternalAuthTokenHash.HashBase64Url(bindingNonce)
        );

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdTrackedWithTenantAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);
        userRepo
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);

        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCodeWithStep(operationalUser.TwoFactorSecret!, "123456", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 1000L;
                return true;
            });

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        sessionIssuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            AccessToken: "access-token-cluba",
                            RefreshToken: "refresh-token-cluba",
                            ExpiresAt: DateTime.UtcNow.AddMinutes(30),
                            StaySignedIn: true,
                            SubscriptionStatus: "Active",
                            EditionName: "Enterprise"
                        ),
                        IssuedRefreshToken: null,
                        UserTokenData: null,
                        UsedPendingTicketChallenge: false
                    )
                )
            );

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(domainA);

        var verifyHandler = new Verify2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets,
            sessionIssuerService: sessionIssuer,
            handoffStore: handoffStore,
            redirectUriValidator: redirectValidator,
            tenantDomainRepository: domainRepo,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            )
        );

        var verifyResult = await verifyHandler.Handle(
            new Verify2FACommand(
                Identifier: string.Empty,
                Password: null,
                TwoFactorCode: "123456",
                TwoFactorPendingToken: pendingToken,
                StaySignedIn: true,
                ReturnOrigin: "https://portal.cluba.com",
                ReturnPath: "/billing?tab=invoices"
            ),
            CancellationToken.None
        );

        verifyResult.IsSuccess.Should().BeTrue();
        verifyResult.Value.HandoffCode.Should().NotBeNullOrWhiteSpace();
        verifyResult.Value.HandoffState.Should().NotBeNullOrWhiteSpace();
        verifyResult.Value.ReturnOrigin.Should().Be("https://portal.cluba.com");
        verifyResult.Value.ReturnPath.Should().Be("/billing?tab=invoices");
        // Central auth origin never receives raw session tokens when bridging to custom domain
        verifyResult.Value.AccessToken.Should().BeEmpty();
        verifyResult.Value.RefreshToken.Should().BeEmpty();

        // Pending 2FA ticket must be atomically consumed (replay rejected)
        (await pendingTickets.PeekAsync(pendingToken)).Should().BeNull();

        // Custom domain `/api/auth/session/establish` redeems the single-use SHA-256 handoff ticket
        var redeemHandler = new RedeemExternalAuthHandoffCommandHandler(
            handoffStore,
            Substitute.For<ICurrentUser>(),
            CreateIdEncryption(),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer()
        );

        var redeemed = await redeemHandler.Handle(
            new RedeemExternalAuthHandoffCommand(
                verifyResult.Value.HandoffCode!,
                verifyResult.Value.HandoffState!,
                "https://portal.cluba.com",
                bindingNonce
            ),
            CancellationToken.None
        );
        redeemed.IsSuccess.Should().BeTrue();
        redeemed.Value.Type.Should().Be("user");
        redeemed.Value.Requires2FA.Should().BeFalse();
        redeemed.Value.AccessToken.Should().Be("access-token-cluba");
        redeemed.Value.RefreshToken.Should().Be("refresh-token-cluba");
        redeemed.Value.ReturnOrigin.Should().Be("https://portal.cluba.com");
        redeemed.Value.ReturnPath.Should().Be("/billing?tab=invoices");
        redeemed.Value.StaySignedIn.Should().BeTrue();

        // Replaying the post-MFA handoff ticket must fail closed
        var replay = await redeemHandler.Handle(
            new RedeemExternalAuthHandoffCommand(
                verifyResult.Value.HandoffCode!,
                verifyResult.Value.HandoffState!,
                "https://portal.cluba.com",
                bindingNonce
            ),
            CancellationToken.None
        );
        replay.IsFailure.Should().BeTrue();
        replay.Error.Code.Should().Be("SSO_HANDOFF_INVALID");
    }

    [Fact]
    public async Task Verify2FA_CrossTenantCustomDomainOrUntrustedOrigin_FailsClosedWithoutConsumingPendingTicket()
    {
        var cache = CreateAtomicCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var handoffStore = new ExternalAuthHandoffStore(cache, clock);
        var pendingTickets = new TwoFactorPendingTicketService(cache);

        var (clubA, _) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var (_, domainB) = CreateActiveTenantWithDomain("clubb", "portal.clubb.com");
        var userA = Create2FaUser(clubA);
        var pendingToken = await pendingTickets.IssueAsync(userA.Id, "saml", staySignedIn: false);

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdTrackedWithTenantAsync(userA.Id, Arg.Any<CancellationToken>())
            .Returns(userA);
        userRepo.GetByIdIgnoreFiltersAsync(userA.Id, Arg.Any<CancellationToken>()).Returns(userA);

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.clubb.com", Arg.Any<CancellationToken>())
            .Returns(true);
        redirectValidator
            .IsAllowedAsync("https://evil.attacker.example", Arg.Any<CancellationToken>())
            .Returns(false);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.clubb.com", Arg.Any<CancellationToken>())
            .Returns(domainB);

        var verifyHandler = new Verify2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets,
            sessionIssuerService: sessionIssuer,
            handoffStore: handoffStore,
            redirectUriValidator: redirectValidator,
            tenantDomainRepository: domainRepo,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            )
        );

        // Case 1: Cross-tenant verified domain (Tenant A user targeting Tenant B's custom domain)
        var crossTenantResult = await verifyHandler.Handle(
            new Verify2FACommand(
                Identifier: string.Empty,
                Password: null,
                TwoFactorCode: "123456",
                TwoFactorPendingToken: pendingToken,
                ReturnOrigin: "https://portal.clubb.com",
                ReturnPath: "/billing"
            ),
            CancellationToken.None
        );
        crossTenantResult.IsFailure.Should().BeTrue();
        crossTenantResult.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        // Case 2: Untrusted external attacker origin
        var evilResult = await verifyHandler.Handle(
            new Verify2FACommand(
                Identifier: string.Empty,
                Password: null,
                TwoFactorCode: "123456",
                TwoFactorPendingToken: pendingToken,
                ReturnOrigin: "https://evil.attacker.example",
                ReturnPath: "/steal"
            ),
            CancellationToken.None
        );
        evilResult.IsFailure.Should().BeTrue();
        evilResult.Error.Code.Should().Be("INVALID_RETURN_ORIGIN");

        // Case 3: Cross-tenant workspace subdomain (`clubb.admin.scripe.org` for `cluba` user)
        redirectValidator
            .IsAllowedAsync("https://clubb.admin.scripe.org", Arg.Any<CancellationToken>())
            .Returns(true);
        var crossSubdomainResult = await verifyHandler.Handle(
            new Verify2FACommand(
                Identifier: string.Empty,
                Password: null,
                TwoFactorCode: "123456",
                TwoFactorPendingToken: pendingToken,
                ReturnOrigin: "https://clubb.admin.scripe.org",
                ReturnPath: "/dashboard"
            ),
            CancellationToken.None
        );
        crossSubdomainResult.IsFailure.Should().BeTrue();
        crossSubdomainResult.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        // Pending ticket MUST remain unconsumed and no session was minted on rejected origins
        (await pendingTickets.PeekAsync(pendingToken)).Should().NotBeNull();
        await sessionIssuer
            .DidNotReceive()
            .IssueUserSessionAsync(
                Arg.Any<UserSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Verify2FA_PasswordFlowWithReturnOrigin_RejectsCrossOriginHandoffRequest()
    {
        var (clubA, domainA) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var operationalUser = Create2FaUser(clubA);
        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdentifierForLoginAsync(
                operationalUser.Username,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(operationalUser);
        userRepo
            .GetByIdIgnoreFiltersAsync(operationalUser.Id, Arg.Any<CancellationToken>())
            .Returns(operationalUser);

        var verifyHandler = new Verify2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>(),
            handoffStore: Substitute.For<IExternalAuthHandoffStore>(),
            redirectUriValidator: Substitute.For<IExternalRedirectUriValidator>(),
            tenantDomainRepository: Substitute.For<ITenantDomainRepository>(),
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            )
        );

        var result = await verifyHandler.Handle(
            new Verify2FACommand(
                Identifier: operationalUser.Username,
                Password: "Password123!",
                TwoFactorCode: "123456",
                ReturnOrigin: "https://portal.cluba.com",
                ReturnPath: "/billing"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("HANDOFF_REQUIRES_PENDING_TICKET");
    }

    [Fact]
    public async Task VerifyCustomerAccount2FA_PendingSsoWithVerifiedCustomDomain_MintsCustomerAccountHandoffAndSanitizesOpenRedirect()
    {
        var cache = CreateAtomicCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var handoffStore = new ExternalAuthHandoffStore(cache, clock);
        var pendingTickets = new TwoFactorPendingTicketService(cache);

        var (clubA, domainA) = CreateActiveTenantWithDomain("cluba", "portal.cluba.com");
        var customerAccount = new CustomerAccountEntity
        {
            Id = Guid.NewGuid(),
            Username = "member-cluba",
            Email = "member@cluba.example.com",
            PasswordHash = "unused-for-sso",
            TenantId = clubA.Id,
            Tenant = clubA,
            IsActive = true,
            IsAccountActivated = true,
            IsDeleted = false,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
        };
        var pendingToken = await pendingTickets.IssueForCustomerAccountAsync(
            customerAccount.Id,
            "oidc",
            staySignedIn: false
        );
        var bindingNonce = ExternalAuthTokenHash.NewToken();
        await pendingTickets.BindReturnContextAsync(
            pendingToken,
            "https://portal.cluba.com",
            "/",
            ExternalAuthTokenHash.HashBase64Url(bindingNonce)
        );

        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetByIdTrackedWithTenantAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        customerAccountRepo
            .GetByIdIgnoreFiltersAsync(customerAccount.Id, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var tfa = Substitute.For<ITfaService>();
        tfa.VerifyCodeWithStep(customerAccount.TwoFactorSecret!, "654321", out Arg.Any<long>())
            .Returns(ci =>
            {
                ci[2] = 2000L;
                return true;
            });

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        sessionIssuer
            .IssueCustomerAccountSessionAsync(
                Arg.Any<CustomerAccountSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            AccessToken: "user-access-cluba",
                            RefreshToken: "user-refresh-cluba",
                            ExpiresAt: DateTime.UtcNow.AddMinutes(30),
                            StaySignedIn: false
                        ),
                        IssuedRefreshToken: null,
                        UserTokenData: null,
                        UsedPendingTicketChallenge: false
                    )
                )
            );

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator
            .IsAllowedAsync("https://portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(true);
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.cluba.com", Arg.Any<CancellationToken>())
            .Returns(domainA);

        var verifyCustomerAccountHandler = new VerifyCustomerAccount2FACommandHandler(
            customerAccountRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            tfa,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ICurrentUser>(),
            MsOptions.Create(new SecurityOptions()),
            pendingTickets,
            CreateLocalizer(),
            sessionIssuerService: sessionIssuer,
            handoffStore: handoffStore,
            redirectUriValidator: redirectValidator,
            tenantDomainRepository: domainRepo,
            federationOptions: MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            )
        );

        var result = await verifyCustomerAccountHandler.Handle(
            new VerifyCustomerAccount2FACommand(
                Username: string.Empty,
                Password: null,
                Code: "654321",
                TwoFactorPendingToken: pendingToken,
                ReturnOrigin: "https://portal.cluba.com",
                ReturnPath: "//evil.com/phish"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.HandoffCode.Should().NotBeNullOrWhiteSpace();
        result.Value.HandoffState.Should().NotBeNullOrWhiteSpace();
        result.Value.ReturnOrigin.Should().Be("https://portal.cluba.com");
        // Protocol-relative open redirect sanitized to "/"
        result.Value.ReturnPath.Should().Be("/");
        result.Value.AccessToken.Should().BeEmpty();
        result.Value.RefreshToken.Should().BeEmpty();

        var redeemHandler = new RedeemExternalAuthHandoffCommandHandler(
            handoffStore,
            Substitute.For<ICurrentUser>(),
            CreateIdEncryption(),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer()
        );
        var redeemed = await redeemHandler.Handle(
            new RedeemExternalAuthHandoffCommand(
                result.Value.HandoffCode!,
                result.Value.HandoffState!,
                "https://portal.cluba.com",
                bindingNonce
            ),
            CancellationToken.None
        );
        redeemed.IsSuccess.Should().BeTrue();
        redeemed.Value.Type.Should().Be("customer_account");
        redeemed.Value.AccessToken.Should().Be("user-access-cluba");
        redeemed.Value.RefreshToken.Should().Be("user-refresh-cluba");
        redeemed.Value.ReturnPath.Should().Be("/");
    }
}
