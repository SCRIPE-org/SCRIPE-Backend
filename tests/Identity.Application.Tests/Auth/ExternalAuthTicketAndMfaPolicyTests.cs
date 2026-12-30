using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Unit tests covering single-use server-side tickets (<see cref="ExternalAuthStateStore"/>,
/// <see cref="TwoFactorPendingTicketService"/>), <see cref="HybridMfaPolicy"/>,
/// passwordless <see cref="Verify2FACommandHandler"/> / <see cref="Verify2FACommandValidator"/>,
/// and <see cref="UserRepository.GetByEmailAsync"/> anonymous-callback tenant resolution.
/// </summary>
public sealed class ExternalAuthTicketAndMfaPolicyTests
{
    private static ICacheService CreateCache() =>
        new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );

    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        loc.NotFound(Arg.Any<string>()).Returns("not_found");
        return loc;
    }

    private static IIdEncryptionService CreateIdEncryption()
    {
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.ArgAt<string>(0), out var g) ? g : null);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.ArgAt<Guid>(0).ToString("D"));
        return idEnc;
    }

    [Fact]
    public async Task ExternalAuthStateStore_IsSingleUse_AndRejectsReplay()
    {
        var store = new ExternalAuthStateStore(CreateCache());
        var providerId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var state = await store.CreateAsync(
            new ExternalAuthStateTicket
            {
                Protocol = "oidc",
                IdentityProviderId = providerId,
                Purpose = ExternalAuthPurposes.Link,
                Nonce = "nonce-123",
                CodeVerifier = "pkce-verifier",
                RedirectUri = "https://admin.scripe.org/sso/callback",
                LinkUserId = userId,
            }
        );

        var first = await store.ConsumeAsync(state);
        first.Should().NotBeNull();
        first!.IdentityProviderId.Should().Be(providerId);
        first.Purpose.Should().Be(ExternalAuthPurposes.Link);
        first.LinkUserId.Should().Be(userId);
        first.Nonce.Should().Be("nonce-123");

        var replay = await store.ConsumeAsync(state);
        replay.Should().BeNull();
    }

    [Fact]
    public async Task TwoFactorPendingTicketService_UserAndUserSeparation_AttemptCap_AndSingleUse()
    {
        var cache = CreateCache();
        var svc = new TwoFactorPendingTicketService(cache);
        var userId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();

        var userToken = await svc.IssueAsync(userId, "oidc", staySignedIn: true);
        var peeked = await svc.PeekAsync(userToken);
        peeked.Should().NotBeNull();
        peeked!.UserId.Should().Be(userId);
        peeked.CustomerAccountId.Should().BeNull();
        peeked.StaySignedIn.Should().BeTrue();

        // Raw token must never appear verbatim in cache: only its SHA-256 hex digest is stored.
        (await cache.ExistsAsync($"auth:2fa-pending:{userToken}"))
            .Should()
            .BeFalse();
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userToken)));
        (await cache.ExistsAsync($"auth:2fa-pending:{expectedHash}")).Should().BeTrue();

        // 5 failed attempts destroy the ticket.
        for (var i = 0; i < 5; i++)
            await svc.RecordFailureAsync(userToken);
        (await svc.PeekAsync(userToken)).Should().BeNull();
        (await svc.ConsumeAsync(userToken)).Should().BeNull();

        // User ticket binds UserId (UserId empty) and consumes once.
        var customerAccountToken = await svc.IssueForCustomerAccountAsync(customerAccountId, "user:external");
        var userConsumed = await svc.ConsumeAsync(customerAccountToken);
        userConsumed.Should().NotBeNull();
        userConsumed!.UserId.Should().Be(Guid.Empty);
        userConsumed.CustomerAccountId.Should().Be(customerAccountId);
        (await svc.ConsumeAsync(customerAccountToken)).Should().BeNull();
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    public void HybridMfaPolicy_EvaluatesExpectedDecision(
        bool is2FaEnabled,
        bool trustIdpMfa,
        bool mfaSatisfied,
        bool expectedRequires2Fa
    )
    {
        var user = new global::Identity.Domain.Entities.User { IsTwoFactorEnabled = is2FaEnabled };
        HybridMfaPolicy
            .RequiresSecondFactor(user, trustIdpMfa, mfaSatisfied)
            .Should()
            .Be(expectedRequires2Fa);
    }

    [Fact]
    public void Verify2FACommandValidator_EnforcesMutualExclusivityBetweenPasswordAndPendingToken()
    {
        var validator = new Verify2FACommandValidator();

        validator.Validate(new Verify2FACommand("a@b.c", "pw", "123456")).IsValid.Should().BeTrue();
        validator
            .Validate(new Verify2FACommand("", null, "123456", TwoFactorPendingToken: "tok"))
            .IsValid.Should()
            .BeTrue();

        // Both set => invalid.
        validator
            .Validate(new Verify2FACommand("a@b.c", "pw", "123456", TwoFactorPendingToken: "tok"))
            .IsValid.Should()
            .BeFalse();
        // Neither set => invalid.
        validator
            .Validate(new Verify2FACommand("a@b.c", null, "123456"))
            .IsValid.Should()
            .BeFalse();
    }

    [Fact]
    public async Task Verify2FACommandHandler_PendingTicket_RejectsCrossAccount_UserTicket_AndReplay_AndCountsLockout()
    {
        var cache = CreateCache();
        var pendingTickets = new TwoFactorPendingTicketService(cache);
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Username = "alice",
            Email = "alice@acme.org",
            PasswordHash = "unused-on-pending-path",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            TwoFactorSecret = "JBSWY3DPEHPK3PXP",
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "acme",
                Name = "Acme",
            },
        };

        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetByIdTrackedWithTenantAsync(userId, Arg.Any<CancellationToken>())
            .Returns(user);
        userRepo.GetWithRolesAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var tfaService = Substitute.For<ITfaService>();
        tfaService.VerifyCode(user.TwoFactorSecret, "654321").Returns(true);
        tfaService.HashCode("654321").Returns("hash-654321");

        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        RefreshToken? persistedRefresh = null;
        await refreshRepo.AddAsync(
            Arg.Do<RefreshToken>(rt => persistedRefresh = rt),
            Arg.Any<CancellationToken>()
        );

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateUserToken(userId, "alice", tenantId, Arg.Any<string?>(), false)
            .Returns("jwt-ok");
        jwt.GenerateRefreshToken().Returns("refresh-ok");

        var sec = Substitute.For<IUserSecurityService>();
        sec.ExtractTokenData(user)
            .Returns(
                new DTOs.Auth.TokenGenerationModel(
                    ["User"],
                    ["user.read"],
                    tenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var handler = new Verify2FACommandHandler(
            userRepo,
            refreshRepo,
            Substitute.For<IPasswordHasher>(),
            jwt,
            tfaService,
            Substitute.For<IIdentityUnitOfWork>(),
            sec,
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new SecurityOptions { MaxFailedAttempts = 3, LockoutMinutes = 15 }
            ),
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            CreateIdEncryption(),
            Substitute.For<ISubscriptionStatusProvider>(),
            pendingTickets
        );

        // User-bound ticket cannot redeem on user Verify2FA.
        var customerAccountToken = await pendingTickets.IssueForCustomerAccountAsync(
            Guid.NewGuid(),
            "user:external"
        );
        var userReject = await handler.Handle(
            new Verify2FACommand("", null, "654321", TwoFactorPendingToken: customerAccountToken),
            CancellationToken.None
        );
        userReject.IsSuccess.Should().BeFalse();

        // User ticket rejects mismatched Identifier.
        var pending = await pendingTickets.IssueAsync(userId, "oidc", staySignedIn: true);
        var mismatch = await handler.Handle(
            new Verify2FACommand(
                "mallory@evil.com",
                null,
                "654321",
                TwoFactorPendingToken: pending
            ),
            CancellationToken.None
        );
        mismatch.IsSuccess.Should().BeFalse();

        // Wrong TOTP increments FailedLoginAttempts and records failure on ticket.
        var wrongCode = await handler.Handle(
            new Verify2FACommand("", null, "000000", TwoFactorPendingToken: pending),
            CancellationToken.None
        );
        wrongCode.IsSuccess.Should().BeFalse();
        user.FailedLoginAttempts.Should().Be(1);

        // Valid TOTP succeeds without a password, sets persistent refresh lifetime, resets failures, and blocks replay.
        var ok = await handler.Handle(
            new Verify2FACommand("", null, "654321", TwoFactorPendingToken: pending),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.AccessToken.Should().Be("jwt-ok");
        ok.Value.StaySignedIn.Should().BeTrue();
        persistedRefresh.Should().NotBeNull();
        persistedRefresh!.StaySignedIn.Should().BeTrue();
        (persistedRefresh.ExpiresAt - persistedRefresh.CreatedAt)
            .TotalDays.Should()
            .BeGreaterThan(6.5);
        user.FailedLoginAttempts.Should().Be(0);

        var replay = await handler.Handle(
            new Verify2FACommand("", null, "654321", TwoFactorPendingToken: pending),
            CancellationToken.None
        );
        replay.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UserRepository_GetByEmailAsync_FindsTenantUserInAnonymousContext_AndExcludesSoftDeleted()
    {
        var tenantId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");

        await using (var seed = IdentityTestDbContextFactory.Create(tenantId, dbName))
        {
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Code = "ahly",
                    Name = "Ahly",
                    IsActive = true,
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Username = "coach",
                    Email = "coach@ahly.club",
                    PasswordHash = "H",
                    IsActive = true,
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Username = "deleted",
                    Email = "deleted@ahly.club",
                    PasswordHash = "H",
                    IsActive = true,
                    IsDeleted = true,
                    DeletedAt = DateTime.UtcNow,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Anonymous callback has CurrentUser.TenantId == null.
        await using var anonymousCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        var repo = new UserRepository(anonymousCtx, currentUser);

        var found = await repo.GetByEmailAsync("coach@ahly.club", tenantId);
        found.Should().NotBeNull();
        found!.Username.Should().Be("coach");
        found.Tenant.Should().NotBeNull();

        (await repo.GetByEmailAsync("deleted@ahly.club", tenantId)).Should().BeNull();
        // Null tenantId strictly scopes to platform users (TenantId == null) — never leaks tenant users.
        (await repo.GetByEmailAsync("coach@ahly.club", tenantId: null))
            .Should()
            .BeNull();
    }
}
