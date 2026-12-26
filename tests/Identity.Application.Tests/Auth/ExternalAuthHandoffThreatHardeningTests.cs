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
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.User;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying post-MFA handoff threat mitigations (#256, #266, #270):
/// - Non-pending / password 2FA requests carrying <c>ReturnOrigin</c> or <c>ReturnPath</c> fail closed
///   before touching account repositories (zero account enumeration oracle) and fail FluentValidation.
/// - Workspace selection suppresses <c>AccessToken</c>/<c>RefreshToken</c> when a cross-origin handoff issues
///   and binds <c>ReturnOrigin</c>/<c>ReturnPath</c> onto federated <see cref="TwoFactorPendingTicket"/>s.
/// - <see cref="PostMfaHandoffHelper"/> blocks Platform Admins / missing tenant codes on <c>.admin.</c> subdomains,
///   non-federated pending-ticket sources, and origin pivots away from the bound ticket origin.
/// - <see cref="RedeemExternalAuthHandoffCommandHandler"/> enforces tenant health, caller <c>Origin</c> matching,
///   and defers <c>ExternalLogins</c> persistence until authenticated redemption verifies <c>ExpectedLinkAdminId</c>.
/// </summary>
public sealed class ExternalAuthHandoffThreatHardeningTests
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

    private static ExternalAuthHandoffStore CreateHandoffStore(ICacheService cache)
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_ => DateTime.UtcNow);
        return new ExternalAuthHandoffStore(cache, clock);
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
                keys[ci.ArgAt<string>(0)] = ci.ArgAt<object>(1);
                return inner.SetAsync(
                    ci.ArgAt<string>(0),
                    ci.ArgAt<object>(1),
                    ci.ArgAt<TimeSpan?>(2),
                    ci.ArgAt<CancellationToken>(3)
                );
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
                var added = keys.TryAdd(ci.ArgAt<string>(0), ci.ArgAt<object>(1));
                if (added)
                    _ = inner.SetAsync(
                        ci.ArgAt<string>(0),
                        ci.ArgAt<object>(1),
                        ci.ArgAt<TimeSpan?>(2),
                        ci.ArgAt<CancellationToken>(3)
                    );
                return Task.FromResult(added);
            });
        spy.RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                keys.TryRemove(ci.ArgAt<string>(0), out _);
                return inner.RemoveAsync(ci.ArgAt<string>(0), ci.ArgAt<CancellationToken>(1));
            });
        return spy;
    }

    [Fact]
    public async Task Verify2FA_AdminAndUser_NonPendingOriginOrPath_FailsBeforeAccountLookupAndValidation()
    {
        var adminValidator = new Verify2FACommandValidator();
        (
            await adminValidator.ValidateAsync(
                new Verify2FACommand("a", "pw", "123456", ReturnOrigin: "https://portal.a.com")
            )
        )
            .IsValid.Should()
            .BeFalse();

        var userValidator = new VerifyCustomerAccount2FACommandValidator();
        (
            await userValidator.ValidateAsync(
                new VerifyCustomerAccount2FACommand("u", "pw", "123456", ReturnPath: "/home")
            )
        )
            .IsValid.Should()
            .BeFalse();

        var adminRepo = Substitute.For<IUserRepository>();
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var adminHandler = new Verify2FACommandHandler(
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IAuditService>(),
            MsOptions.Create(new SecurityOptions()),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<ITwoFactorPendingTicketService>()
        );
        var adminRes = await adminHandler.Handle(
            new Verify2FACommand(
                "missing@x.com",
                "pw",
                "123456",
                ReturnOrigin: "https://portal.a.com"
            ),
            CancellationToken.None
        );
        adminRes.IsFailure.Should().BeTrue();
        adminRes.Error.Code.Should().Be("HANDOFF_REQUIRES_PENDING_TICKET");
        await adminRepo
            .DidNotReceiveWithAnyArgs()
            .GetByIdentifierForLoginAsync(default!, default, default);

        var userHandler = new VerifyCustomerAccount2FACommandHandler(
            userRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IJwtService>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ICurrentUser>(),
            MsOptions.Create(new SecurityOptions()),
            Substitute.For<ITwoFactorPendingTicketService>(),
            CreateLocalizer()
        );
        var userRes = await userHandler.Handle(
            new VerifyCustomerAccount2FACommand("missing@x.com", "pw", "123456", ReturnPath: "/x"),
            CancellationToken.None
        );
        userRes.IsFailure.Should().BeTrue();
        userRes.Error.Code.Should().Be("HANDOFF_REQUIRES_PENDING_TICKET");
        await userRepo.DidNotReceiveWithAnyArgs().GetByUsernameOrEmailAsync(default!, default);
    }

    [Fact]
    public async Task PostMfaHelper_BlocksPlatformAdminSubdomain_NonFederatedSource_AndOriginPivot()
    {
        var fedOpts = new CentralFederationOptions
        {
            Enabled = true,
            EnableUnifiedHandoffTicket = true,
        };
        var handoffStore = CreateHandoffStore(CreateAtomicCache());
        var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
        redirectVal.IsAllowedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        // Platform admin (null TenantId) and unknown tenant code fail closed on `{code}.admin.{root}`
        var platErr = await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            new Uri("https://ahly.admin.scripe.org"),
            null,
            null,
            null,
            CancellationToken.None
        );
        platErr!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        var missingCodeErr = await PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            new Uri("https://ahly.admin.scripe.org"),
            Guid.NewGuid(),
            null,
            null,
            CancellationToken.None
        );
        missingCodeErr!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");

        // Non-federated sources (magic-link / customer_account:login) cannot mint cross-origin handoff
        var magicRes = await PostMfaHandoffHelper.ValidateForPrincipalAsync(
            "https://ahly.admin.scripe.org",
            "/",
            isPendingPath: true,
            Guid.NewGuid(),
            "ahly",
            fedOpts,
            handoffStore,
            redirectVal,
            null,
            CancellationToken.None,
            new TwoFactorPendingTicket(Guid.NewGuid(), "magic-link", false, 0)
        );
        magicRes.IsFailure.Should().BeTrue();
        magicRes.Error.Code.Should().Be("HANDOFF_REQUIRES_PENDING_TICKET");

        // Pivoted origin away from bound TwoFactorPendingTicket.ReturnOrigin fails closed
        var pivotRes = await PostMfaHandoffHelper.ValidateForPrincipalAsync(
            "https://zamalek.admin.scripe.org",
            "/",
            isPendingPath: true,
            Guid.NewGuid(),
            "ahly",
            fedOpts,
            handoffStore,
            redirectVal,
            null,
            CancellationToken.None,
            new TwoFactorPendingTicket(
                Guid.NewGuid(),
                "oidc",
                false,
                0,
                ReturnOrigin: "https://ahly.admin.scripe.org"
            )
        );
        pivotRes.IsFailure.Should().BeTrue();
        pivotRes.Error.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
    }

    [Fact]
    public async Task WorkspaceSelection_SuppressesDualTokensWhenHandoffIssues_AndBindsPending2FAOrigin()
    {
        var cache = CreateAtomicCache();
        var pendingTickets = new TwoFactorPendingTicketService(cache);
        var handoffStore = CreateHandoffStore(cache);
        var idEnc = CreateIdEncryption();
        var tenantId = Guid.NewGuid();
        var admin = new AdminEntity
        {
            Id = Guid.NewGuid(),
            Username = "admin.a",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "ahly",
                Name = "Ahly",
                IsActive = true,
            },
        };
        var idpId = Guid.NewGuid();

        var admins = Substitute.For<IUserRepository>();
        admins
            .GetByIdsWithTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([admin]);
        var logins = Substitute.For<IExternalLoginRepository>();
        logins
            .GetByAdminAndIdentityProviderAsync(
                admin.Id,
                idpId,
                "Google",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new ExternalLogin
                {
                    Id = Guid.NewGuid(),
                    UserId = admin.Id,
                    IdentityProviderId = idpId,
                    ProviderName = "Google",
                    ProviderKey = "sub-1",
                }
            );
        var adminSessions = Substitute.For<IExternalAdminSessionService>();
        adminSessions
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
                    "secret-jwt",
                    "secret-refresh",
                    DateTime.UtcNow.AddMinutes(15),
                    false,
                    false,
                    "Active",
                    null,
                    null
                )
            );

        var redirectVal = Substitute.For<IExternalRedirectUriValidator>();
        redirectVal
            .IsAllowedAsync("https://ahly.admin.scripe.org", Arg.Any<CancellationToken>())
            .Returns(true);
        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );
        var handler = new CompleteOidcWorkspaceSelectionCommandHandler(
            cache,
            idEnc,
            admins,
            logins,
            adminSessions,
            CreateLocalizer(),
            handoffStore: handoffStore,
            federationOptions: opts,
            redirectUriValidator: redirectVal,
            twoFactorTickets: pendingTickets
        );

        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash("tok-1")}",
            new SsoTempLoginData
            {
                AdminIds = [admin.Id],
                IdentityProviderId = idpId,
                ProviderId = idEnc.Encrypt(idpId),
                ProviderName = "Google",
                ProviderKey = "sub-1",
                Email = "a@ahly.eg",
                ReturnOrigin = "https://ahly.admin.scripe.org",
                ReturnPath = "/crm",
                Protocol = "oidc",
            },
            TimeSpan.FromMinutes(5)
        );

        var res = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand("tok-1", idEnc.Encrypt(tenantId), null),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
        res.Value.HandoffCode.Should().NotBeNullOrEmpty();
        res.Value.AccessToken.Should().BeEmpty();
        res.Value.RefreshToken.Should().BeEmpty();

        // When chosen workspace requires Hybrid-2FA, handler binds destination origin onto the TwoFactorPendingTicket
        adminSessions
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
                    true,
                    "mfa-tok-bind",
                    "",
                    "",
                    DateTime.MinValue,
                    false,
                    false,
                    null,
                    null,
                    null
                )
            );
        await pendingTickets.IssueAsync(admin.Id, "oidc", false);
        var boundToken = await pendingTickets.IssueAsync(admin.Id, "oidc", false);
        adminSessions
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
                    true,
                    boundToken,
                    "",
                    "",
                    DateTime.MinValue,
                    false,
                    false,
                    null,
                    null,
                    null
                )
            );
        await cache.SetAsync(
            $"auth:ext-ws-select:{ExternalAuthTokenHash.Hash("tok-2fa")}",
            new SsoTempLoginData
            {
                AdminIds = [admin.Id],
                IdentityProviderId = idpId,
                ProviderId = idEnc.Encrypt(idpId),
                ProviderName = "Google",
                ProviderKey = "sub-1",
                Email = "a@ahly.eg",
                ReturnOrigin = "https://ahly.admin.scripe.org",
                ReturnPath = "/billing",
                Protocol = "oidc",
            },
            TimeSpan.FromMinutes(5)
        );
        var mfaRes = await handler.Handle(
            new CompleteOidcWorkspaceSelectionCommand("tok-2fa", idEnc.Encrypt(tenantId), null),
            CancellationToken.None
        );
        mfaRes.IsSuccess.Should().BeTrue();
        (await pendingTickets.PeekAsync(boundToken))!
            .ReturnOrigin.Should()
            .Be("https://ahly.admin.scripe.org");
    }

    [Fact]
    public async Task DeferredLinkAndHandoffRedeem_EnforceCallerOwnership_OriginBinding_AndTenantHealth()
    {
        var cache = CreateAtomicCache();
        var store = CreateHandoffStore(cache);
        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );
        var idEnc = CreateIdEncryption();
        var loc = CreateLocalizer();
        var idpId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var validator = new RedeemExternalAuthHandoffCommandValidator();
        (await validator.ValidateAsync(new RedeemExternalAuthHandoffCommand("", "s")))
            .IsValid.Should()
            .BeFalse();

        // 1. Anonymous OIDC link with DeferLinkCommit=true performs zero ExternalLogin DB writes
        var oidcClient = Substitute.For<IOidcClientService>();
        oidcClient
            .HandleCentralCallbackAsync("c", "s", Arg.Any<CancellationToken>())
            .Returns(
                new OidcUserInfo
                {
                    IdentityProviderId = idpId,
                    ProviderName = "google",
                    Subject = "sub-99",
                    Email = "a@x.com",
                    EnabledForAdmins = true,
                    Purpose = ExternalAuthPurposes.Link,
                    LinkAdminId = ownerId,
                    LinkTenantId = tenantId,
                    ReturnOrigin = "https://portal.x.com",
                }
            );
        var ownerAdmin = new AdminEntity
        {
            Id = ownerId,
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "x",
                Name = "X",
                IsActive = true,
            },
        };
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdIgnoreFiltersAsync(ownerId, Arg.Any<CancellationToken>())
            .Returns(ownerAdmin);
        adminRepo.GetWithRolesAsync(ownerId, Arg.Any<CancellationToken>()).Returns(ownerAdmin);
        var loginRepo = Substitute.For<IExternalLoginRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var oidcHandler = new ProcessOidcCallbackCommandHandler(
            oidcClient,
            loginRepo,
            adminRepo,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IExternalAdminSessionService>(),
            uow,
            idEnc,
            cache,
            loc,
            Substitute.For<ITenantDomainRepository>()
        );
        var oidcRes = await oidcHandler.Handle(
            new ProcessOidcCallbackCommand(
                "",
                "c",
                null,
                "s",
                "",
                null,
                CentralStateOnly: true,
                DeferLinkCommit: true
            ),
            CancellationToken.None
        );
        oidcRes.IsSuccess.Should().BeTrue();
        oidcRes.Value.DeferExternalLinkCommit.Should().BeTrue();
        await loginRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        // 2. Wrong admin fails closed with zero DB commit; owner admin commits ExternalLogin; wrong caller Origin & suspended tenant fail
        var pendingLink = new ExternalAuthPendingLinkData(
            ownerId,
            idpId,
            "google",
            "sub-99",
            "a@x.com",
            null
        );
        var linkTicket = new ExternalAuthHandoffTicket
        {
            State = "st-link",
            Protocol = "oidc",
            Purpose = ExternalAuthPurposes.Link,
            PrincipalType = "user",
            ExpectedLinkAdminId = ownerId,
            TargetTenantId = tenantId,
            Linked = true,
            PendingExternalLink = pendingLink,
        };
        var attackerHandle = await store.CreateAsync(linkTicket);
        var attackerUser = Substitute.For<ICurrentUser>();
        attackerUser.IsAuthenticated.Returns(true);
        attackerUser.Id.Returns(Guid.NewGuid());
        var attackerRedeem = new RedeemExternalAuthHandoffCommandHandler(
            store,
            attackerUser,
            idEnc,
            opts,
            loc,
            adminRepo,
            externalLoginRepository: loginRepo,
            unitOfWork: uow
        );
        (
            await attackerRedeem.Handle(
                new RedeemExternalAuthHandoffCommand(attackerHandle.Code, attackerHandle.State),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);
        await loginRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);

        var ownerHandle = await store.CreateAsync(linkTicket);
        var ownerUser = Substitute.For<ICurrentUser>();
        ownerUser.IsAuthenticated.Returns(true);
        ownerUser.Id.Returns(ownerId);
        var ownerRedeem = new RedeemExternalAuthHandoffCommandHandler(
            store,
            ownerUser,
            idEnc,
            opts,
            loc,
            adminRepo,
            externalLoginRepository: loginRepo,
            unitOfWork: uow
        );
        (
            await ownerRedeem.Handle(
                new RedeemExternalAuthHandoffCommand(ownerHandle.Code, ownerHandle.State),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        await loginRepo
            .Received(1)
            .AddAsync(
                Arg.Is<ExternalLogin>(l => l.UserId == ownerId && l.ProviderKey == "sub-99"),
                Arg.Any<CancellationToken>()
            );

        var suspendedTenant = new Tenant
        {
            Id = tenantId,
            Code = "x",
            Name = "X",
            IsActive = true,
            IsSuspended = true,
        };
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(suspendedTenant);
        var bindingNonce = ExternalAuthTokenHash.NewToken();
        var loginTicket = new ExternalAuthHandoffTicket
        {
            State = "st-login",
            Protocol = "oidc",
            Purpose = ExternalAuthPurposes.Login,
            PrincipalType = "user",
            ReturnOrigin = "https://portal.x.com",
            TargetTenantId = tenantId,
            AccessToken = "jwt",
            BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(bindingNonce),
        };
        var hOrigin = await store.CreateAsync(loginTicket);
        (
            await ownerRedeem.Handle(
                new RedeemExternalAuthHandoffCommand(
                    hOrigin.Code,
                    hOrigin.State,
                    "https://evil.com",
                    bindingNonce
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        var hSusp = await store.CreateAsync(loginTicket);
        var suspRedeem = new RedeemExternalAuthHandoffCommandHandler(
            store,
            ownerUser,
            idEnc,
            opts,
            loc,
            tenantRepository: tenantRepo
        );
        (
            await suspRedeem.Handle(
                new RedeemExternalAuthHandoffCommand(
                    hSusp.Code,
                    hSusp.State,
                    "https://portal.x.com",
                    bindingNonce
                ),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.AccountDeactivated);
    }
}
