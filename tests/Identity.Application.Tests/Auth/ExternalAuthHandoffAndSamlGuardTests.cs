using System.Collections.Concurrent;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Security and functional unit tests for unified SHA-256 external handoff tickets (<c>GAP-04</c>),
/// constant-time state verification, link-purpose isolation, return path sanitization, and global
/// SAML cross-tenant verified-domain auto-link guards (<c>SEC-SAML-01</c>).
/// </summary>
public sealed class ExternalAuthHandoffAndSamlGuardTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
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

    private static (
        ICacheService Cache,
        ConcurrentDictionary<string, object> Backing
    ) CreateSpyCache()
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
        return (spy, keys);
    }

    [Fact]
    public async Task RedeemExternalAuthHandoff_ConcurrentRedemption_SucceedsOnceViaAtomicSha256Claim()
    {
        var (cache, keys) = CreateSpyCache();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var store = new ExternalAuthHandoffStore(cache, clock);

        var nonce = ExternalAuthTokenHash.NewToken();
        var handle = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = "oidc",
                Purpose = ExternalAuthPurposes.Login,
                ReturnOrigin = "https://portal.club.com",
                ReturnPath = "/dashboard?tab=billing",
                StaySignedIn = true,
                PrincipalType = "user",
                AccessToken = "jwt-access",
                RefreshToken = "jwt-refresh",
                ExpiresAt = DateTime.UtcNow.AddMinutes(15),
                BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(nonce),
            }
        );

        keys.Keys.Should()
            .Contain(k => k == $"auth:ext-handoff:{ExternalAuthTokenHash.Hash(handle.Code)}");
        keys.Keys.Should().NotContain(k => k.Contains(handle.Code, StringComparison.Ordinal));

        var currentUser = Substitute.For<ICurrentUser>();
        var handler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            currentUser,
            CreateIdEncryption(),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer()
        );

        var outcomes = await Task.WhenAll(
            Enumerable
                .Range(0, 10)
                .Select(_ =>
                    handler.Handle(
                        new RedeemExternalAuthHandoffCommand(
                            handle.Code,
                            handle.State,
                            "https://portal.club.com",
                            nonce
                        ),
                        CancellationToken.None
                    )
                )
        );

        var successes = outcomes.Where(r => r.IsSuccess).ToList();
        successes.Should().HaveCount(1);
        successes[0].Value.AccessToken.Should().Be("jwt-access");
        successes[0].Value.ReturnPath.Should().Be("/dashboard?tab=billing");
        successes[0].Value.StaySignedIn.Should().BeTrue();
        outcomes.Count(r => r.IsFailure).Should().Be(9);
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(900, 120)]
    public async Task LoginHandoff_CapsCacheAndHandleAtJwtOrTicketExpiry(
        int tokenSeconds,
        int expectedSeconds
    )
    {
        var (cache, _) = CreateSpyCache();
        var clock = Substitute.For<IDateTimeProvider>();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        clock.UtcNow.Returns(now);
        var store = new ExternalAuthHandoffStore(cache, clock);
        var handle = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = "state",
                Protocol = "oidc",
                Purpose = ExternalAuthPurposes.Login,
                PrincipalType = "user",
                AccessToken = "access",
                RefreshToken = "refresh",
                ExpiresAt = now.AddSeconds(tokenSeconds).AddMilliseconds(750),
            }
        );

        handle.ExpiresAtUtc.Should().Be(now.AddSeconds(expectedSeconds));
        await cache
            .Received(1)
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<ExternalAuthHandoffTicket>(),
                TimeSpan.FromSeconds(expectedSeconds),
                Arg.Any<CancellationToken>()
            );

        // The memory cache uses wall time, so advancing the injected clock leaves a stale entry.
        clock.UtcNow.Returns(handle.ExpiresAtUtc);
        var expired = await store.ConsumeAsync(handle.Code, handle.State);
        expired.Status.Should().Be(ExternalAuthHandoffConsumeStatus.NotFoundOrExpired);
        expired.Ticket.Should().BeNull();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RedeemExternalAuthHandoff_ExpiryAtDelivery_OnlyRejectsCompletedLogin(
        bool requires2FA,
        bool requiresWorkspaceSelection
    )
    {
        var (cache, _) = CreateSpyCache();
        var clock = Substitute.For<IDateTimeProvider>();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        clock.UtcNow.Returns(now);
        var store = new ExternalAuthHandoffStore(cache, clock);
        var nonce = ExternalAuthTokenHash.NewToken();
        var continuation = requires2FA || requiresWorkspaceSelection;
        var handle = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = "state",
                Protocol = "saml",
                Purpose = ExternalAuthPurposes.Login,
                PrincipalType = "user",
                BrowserBindingHash = ExternalAuthTokenHash.HashBase64Url(nonce),
                Requires2FA = requires2FA,
                RequiresWorkspaceSelection = requiresWorkspaceSelection,
                AccessToken = continuation ? null : "access",
                RefreshToken = continuation ? null : "refresh",
                ExpiresAt = continuation ? DateTime.MinValue : now.AddSeconds(60.75),
            }
        );

        // The cache claim succeeds just before the JWT expires during eligibility checks.
        clock.UtcNow.Returns(now.AddSeconds(59));
        var deliveryClock = Substitute.For<IDateTimeProvider>();
        deliveryClock.UtcNow.Returns(now.AddSeconds(60));
        var handler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            Substitute.For<ICurrentUser>(),
            CreateIdEncryption(),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer(),
            clock: deliveryClock
        );
        var result = await handler.Handle(
            new RedeemExternalAuthHandoffCommand(
                handle.Code,
                handle.State,
                BrowserBindingNonce: nonce
            ),
            CancellationToken.None
        );

        if (!continuation)
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be("SSO_HANDOFF_INVALID");
            return;
        }

        handle.ExpiresAtUtc.Should().Be(now.AddSeconds(120));
        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().Be(requires2FA);
        result.Value.RequiresWorkspaceSelection.Should().Be(requiresWorkspaceSelection);
        result.Value.AccessToken.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();
    }

    [Fact]
    public async Task RedeemExternalAuthHandoff_InvalidState_BurnsTicketAgainstSubsequentValidState()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var store = new ExternalAuthHandoffStore(
            new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<MemoryCacheService>.Instance
            ),
            clock
        );

        var handle = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = "real-secret-state-123",
                Protocol = "saml",
                Purpose = ExternalAuthPurposes.Login,
                PrincipalType = "user",
                AccessToken = "jwt-access",
                RefreshToken = "jwt-refresh",
            }
        );

        var handler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            Substitute.For<ICurrentUser>(),
            CreateIdEncryption(),
            MsOptions.Create(
                new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
            ),
            CreateLocalizer()
        );

        var bad = await handler.Handle(
            new RedeemExternalAuthHandoffCommand(handle.Code, "tampered-state"),
            CancellationToken.None
        );
        bad.IsFailure.Should().BeTrue();
        bad.Error.Code.Should().Be("SSO_HANDOFF_STATE_MISMATCH");

        var replay = await handler.Handle(
            new RedeemExternalAuthHandoffCommand(handle.Code, handle.State),
            CancellationToken.None
        );
        replay.IsFailure.Should().BeTrue();
        replay.Error.Code.Should().Be("SSO_HANDOFF_INVALID");
    }

    [Fact]
    public async Task RedeemExternalAuthHandoff_LinkPurpose_NeverMintsTokensAndRejectsMismatchedCaller()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var store = new ExternalAuthHandoffStore(
            new MemoryCacheService(
                new MemoryCache(new MemoryCacheOptions()),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<MemoryCacheService>.Instance
            ),
            clock
        );

        var expectedAdminId = Guid.NewGuid();
        var otherAdminId = Guid.NewGuid();
        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );

        var handle1 = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = "oidc",
                Purpose = ExternalAuthPurposes.Link,
                PrincipalType = "user",
                ExpectedLinkAdminId = expectedAdminId,
                Linked = true,
                ProviderName = "okta",
                Email = "alice@club.com",
                ReturnOrigin = "https://portal.club.com",
                ReturnPath = "//evil.com",
                AccessToken = "should-never-leak",
                RefreshToken = "should-never-leak",
            }
        );

        var attacker = Substitute.For<ICurrentUser>();
        attacker.IsAuthenticated.Returns(true);
        attacker.Id.Returns(otherAdminId);
        var attackerHandler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            attacker,
            CreateIdEncryption(),
            opts,
            CreateLocalizer()
        );
        var denied = await attackerHandler.Handle(
            new RedeemExternalAuthHandoffCommand(handle1.Code, handle1.State),
            CancellationToken.None
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Type.Should().Be(ErrorType.Forbidden);

        var handle2 = await store.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = "oidc",
                Purpose = ExternalAuthPurposes.Link,
                PrincipalType = "user",
                ExpectedLinkAdminId = expectedAdminId,
                Linked = true,
                ProviderName = "okta",
                Email = "alice@club.com",
                ReturnPath = "//evil.com",
                AccessToken = "should-never-leak",
                RefreshToken = "should-never-leak",
            }
        );

        var owner = Substitute.For<ICurrentUser>();
        owner.IsAuthenticated.Returns(true);
        owner.Id.Returns(expectedAdminId);
        var ownerHandler = new RedeemExternalAuthHandoffCommandHandler(
            store,
            owner,
            CreateIdEncryption(),
            opts,
            CreateLocalizer()
        );
        var ok = await ownerHandler.Handle(
            new RedeemExternalAuthHandoffCommand(handle2.Code, handle2.State),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.Linked.Should().BeTrue();
        ok.Value.Purpose.Should().Be(ExternalAuthPurposes.Link);
        ok.Value.ReturnPath.Should().Be("/account/security");
        ok.Value.AccessToken.Should().BeNull();
        ok.Value.RefreshToken.Should().BeNull();
        ok.Value.ExpiresAt.Should().BeNull();
    }

    [Theory]
    [InlineData("//evil.example/steal", "/")]
    [InlineData("///evil.example/steal", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example/phish", "/")]
    [InlineData("file:///etc/passwd", "/")]
    [InlineData("/safe\r\nHeader: evil", "/")]
    [InlineData("/account/security?tab=linked", "/account/security?tab=linked")]
    [InlineData("/billing?tab=invoices", "/billing?tab=invoices")]
    public void ReturnPathSanitizer_EnforcesStrictRelativePaths(string input, string expected) =>
        ReturnPathSanitizer.Sanitize(input).Should().Be(expected);

    [Fact]
    public async Task AuthenticateExternalSamlUser_GlobalSaml_BlocksUntrustedCrossTenantAutoLink_AndAllowsVerifiedDomainWithStaySignedIn()
    {
        var provider = new IdentityProvider
        {
            Id = Guid.NewGuid(),
            Name = "Okta",
            Slug = "okta",
            Protocol = "saml",
            IsActive = true,
            TenantId = null,
            EnabledForAdmins = true,
        };
        var tenantId = Guid.NewGuid();
        var tenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "alice",
            Email = "alice@club.com",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };

        var idpRepo = Substitute.For<IIdentityProviderRepository>();
        idpRepo.GetByIdAsync(provider.Id, Arg.Any<CancellationToken>()).Returns(provider);
        var admins = Substitute.For<IUserRepository>();
        admins
            .FindByEmailAcrossTenantsAsync("alice@club.com", Arg.Any<CancellationToken>())
            .Returns([tenantAdmin]);
        admins
            .GetByIdIgnoreFiltersAsync(tenantAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(tenantAdmin);
        var logins = Substitute.For<IExternalLoginRepository>();
        logins
            .ListByIdentityProviderAndKeyAsync(provider.Id, "sub-1", Arg.Any<CancellationToken>())
            .Returns([]);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("club.com", Arg.Any<CancellationToken>())
            .Returns((TenantDomain?)null);

        var sessions = Substitute.For<IExternalAdminSessionService>();
        var handler = new AuthenticateExternalSamlUserCommandHandler(
            logins,
            admins,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IJwtService>(),
            sessions,
            Substitute.For<ITwoFactorPendingTicketService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            idpRepo,
            CreateLocalizer(),
            tenantDomainRepository: domainRepo
        );

        var blocked = await handler.Handle(
            new AuthenticateExternalSamlUserCommand(
                provider.Id,
                "sub-1",
                "alice@club.com",
                "Alice",
                "10.0.0.1",
                StaySignedIn: true
            ),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be("NO_LINKED_ACCOUNT");

        domainRepo
            .GetActiveVerifiedByDomainAsync("club.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    TenantId = tenantId,
                    Domain = "club.com",
                    IsVerified = true,
                }
            );
        sessions
            .CompleteLoginAsync(
                tenantAdmin.Id,
                "saml",
                false,
                false,
                true,
                "10.0.0.1",
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ExternalAdminLoginOutcome(
                        false,
                        null,
                        "acc",
                        "ref",
                        DateTime.UtcNow.AddHours(1),
                        false,
                        true,
                        "Active",
                        null,
                        "Pro"
                    )
                )
            );

        var allowed = await handler.Handle(
            new AuthenticateExternalSamlUserCommand(
                provider.Id,
                "sub-1",
                "alice@club.com",
                "Alice",
                "10.0.0.1",
                StaySignedIn: true
            ),
            CancellationToken.None
        );
        allowed.IsSuccess.Should().BeTrue();
        allowed.Value.StaySignedIn.Should().BeTrue();
    }
}
