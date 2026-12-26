using System.Collections.Concurrent;
using System.Security.Claims;
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Shared in-memory revocation cache and Sudo harness used by cross-flow security interaction tests.
/// </summary>
internal sealed class CrossFlowRevocationTestHarness : IAccountRevocationCache
{
    private readonly ConcurrentDictionary<Guid, DateTime> _cutoffs = new();
    private readonly ConcurrentDictionary<string, byte> _revokedJtis = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, string> _sessionJtis = new();

    public Task<DateTimeOffset> MarkRevokedAsync(Guid accountId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow.AddSeconds(1);
        _cutoffs[accountId] = now;
        return Task.FromResult(new DateTimeOffset(now, TimeSpan.Zero));
    }

    public Task MarkRevokedAtAsync(
        Guid accountId,
        DateTime revokedAtUtc,
        CancellationToken ct = default
    )
    {
        _cutoffs[accountId] = revokedAtUtc;
        return Task.CompletedTask;
    }

    public Task<bool> IsTokenRevokedAsync(
        Guid accountId,
        DateTime tokenIssuedAtUtc,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            _cutoffs.TryGetValue(accountId, out var cutoff) && tokenIssuedAtUtc <= cutoff
        );

    public Task MarkJtiRevokedAsync(string jti, TimeSpan lifetime, CancellationToken ct = default)
    {
        _revokedJtis[jti] = 1;
        return Task.CompletedTask;
    }

    public Task<bool> IsJtiRevokedAsync(string jti, CancellationToken ct = default) =>
        Task.FromResult(_revokedJtis.ContainsKey(jti));

    public Task BindSessionJtiAsync(
        Guid refreshTokenId,
        string jti,
        TimeSpan lifetime,
        CancellationToken ct = default
    )
    {
        _sessionJtis[refreshTokenId] = jti;
        return Task.CompletedTask;
    }

    public Task<string?> GetSessionJtiAsync(Guid refreshTokenId, CancellationToken ct = default) =>
        Task.FromResult(_sessionJtis.TryGetValue(refreshTokenId, out var jti) ? jti : null);

    public SudoService CreateSudoWithSession(
        Guid adminId,
        global::Identity.Domain.Entities.User admin,
        string jti,
        IDistributedCache? sharedCache = null
    )
    {
        var cache =
            sharedCache
            ?? new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            );
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        var passkeyRepo = Substitute.For<IUserPasskeyRepository>();
        passkeyRepo.GetByAdminIdAsync(adminId, Arg.Any<CancellationToken>()).Returns([]);
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Old!Pass1", "pw-hash").Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.GetClaim("jti").Returns(jti);

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(
            new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("jti", jti)], "Test")),
            }
        );

        return new SudoService(
            cache,
            adminRepo,
            passkeyRepo,
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            hasher,
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-session-recovery-test-key-32!!" }
            ),
            NullLogger<SudoService>.Instance,
            accessor,
            accountRevocationCache: this
        );
    }
}
