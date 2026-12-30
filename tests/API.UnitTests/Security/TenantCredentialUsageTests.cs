using System.Net;
using System.Text;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Features;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Security;

public sealed class TenantCredentialUsageTests
{
    [Theory]
    [InlineData("0", "ApiKey.QuotaExceeded")]
    [InlineData("2", null)]
    [InlineData("-1", "ApiKey.QuotaUnavailable")]
    [InlineData("-2", "ApiKey.QuotaUnavailable")]
    [InlineData("null", "ApiKey.QuotaUnavailable")]
    [InlineData("2147483648", "ApiKey.QuotaUnavailable")]
    [InlineData("no-op", "ApiKey.QuotaUnavailable")]
    [InlineData("invalid", "ApiKey.QuotaUnavailable")]
    [InlineData("unreachable", "ApiKey.QuotaUnavailable")]
    [InlineData("timeout", "ApiKey.QuotaUnavailable")]
    [InlineData("rejected", "ApiKey.QuotaUnavailable")]
    public async Task RemoteLimitsDistinguishAnExplicitZeroFromUnavailable(
        string reply,
        string? expected
    )
    {
        var tenant = Guid.NewGuid();
        var actor = Substitute.For<ICurrentUser>();
        actor.TenantId.Returns(tenant);
        var locks = new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance);
        var keys = Substitute.For<IActiveApiKeyCountReader>();
        var tokens = Substitute.For<IActivePersonalTokenCountReader>();
        var usage = new TenantCredentialUsage(actor, keys, tokens, locks);
        using var client = new HttpClient(new LimitTransport(reply))
        {
            BaseAddress = new Uri("https://entitlements.invalid/"),
        };
        IFeatureChecker features = reply == "no-op"
            ? new NoOpFeatureChecker()
            : new HttpFeatureChecker(client);
        await using var admission = new TenantCredentialAdmission(Substitute.For<IUnitOfWork>());
        var error = await admission.CheckAdditionalAsync(
            tenant, features, usage, null, "ApiKey.QuotaExceeded", null, default
        );

        Assert.Equal(expected, error?.Code);
        if (expected is not null)
        {
            Assert.Empty(keys.ReceivedCalls());
            Assert.Empty(tokens.ReceivedCalls());
        }
    }

    private sealed class LimitTransport(string reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            return reply switch
            {
                "rejected" => throw new Polly.RateLimiting.RateLimiterRejectedException(),
                "timeout" => throw new TimeoutException(),
                "unreachable" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)),
                _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(reply, Encoding.UTF8, "application/json"),
                }),
            };
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OtherTenantsProceedWhileAPersonalTokenWaitsForKeyCommitOrRollback(bool commit)
    {
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var locks = new InMemoryDistributedLock(NullLogger<InMemoryDistributedLock>.Instance);
        var keys = Substitute.For<IActiveApiKeyCountReader>();
        var tokens = Substitute.For<IActivePersonalTokenCountReader>();
        var features = Substitute.For<IFeatureChecker>();
        features.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), default).Returns(1);
        var outer = Substitute.For<IUnitOfWork>();
        outer.HasActiveTransaction.Returns(true);
        IAsyncDisposable? pending = null;
        outer.TryDeferDisposalUntilTransactionEnd(Arg.Do<IAsyncDisposable>(h => pending = h))
            .Returns(true);

        async Task<string?> EnterAsync(Guid id, IUnitOfWork work, bool extending)
        {
            var actor = Substitute.For<ICurrentUser>();
            actor.TenantId.Returns(id);
            var usage = new TenantCredentialUsage(actor, keys, tokens, locks);
            await using var admission = new TenantCredentialAdmission(work);
            var error = await admission.CheckAdditionalAsync(
                id,
                features,
                usage,
                null,
                "full",
                extending ? DateTime.UtcNow.AddMinutes(-1) : null,
                default
            );
            return error?.Code;
        }

        Assert.Null(await EnterAsync(tenant, outer, false));
        Assert.NotNull(pending);
        var extension = EnterAsync(tenant, Substitute.For<IUnitOfWork>(), true);
        try
        {
            Assert.False(extension.IsCompleted);
            Assert.Null(await EnterAsync(other, Substitute.For<IUnitOfWork>(), false));
            if (commit)
                keys.CountActiveAsync(tenant, Arg.Any<DateTime>(), default).Returns(1);
        }
        finally
        {
            await pending.DisposeAsync();
        }

        Assert.Equal(commit ? "full" : null, await extension);
    }

    [Fact]
    public async Task OnlyLiveCredentialsInTheCurrentTenantCountAcrossOwnersAndStores()
    {
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        var now = DateTime.UtcNow;
        var later = now.AddMinutes(1);
        var keyOptions = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var identityOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var keys = new SqlServerIntegrationsDbContext(keyOptions, new DatabaseOptions(), user);
        await using var identity = new SqlServerIdentityDbContext(identityOptions, new DatabaseOptions(), user);

        PersonalAccessToken Token(Guid? owner, DateTime expiry) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = owner,
                UserId = Guid.NewGuid(),
                Name = "Fixture",
                TokenHash = Guid.NewGuid().ToString("N"),
                TokenPrefix = "test",
                ExpiresAtUtc = expiry,
            };

        var revoked = Token(tenant, later);
        revoked.RevokedAtUtc = now;
        var deleted = Token(tenant, later);
        deleted.IsDeleted = true;
        identity.PersonalAccessTokens.AddRange(
            Token(tenant, later),
            Token(tenant, later),
            Token(tenant, now),
            Token(other, later),
            Token(null, later),
            revoked,
            deleted
        );
        for (var i = 0; i < 51; i++)
            identity.PersonalAccessTokens.Add(Token(tenant, now.AddHours(-1)));

        keys.ApiKeys.AddRange(
            new ApiKey { TenantId = tenant },
            new ApiKey { TenantId = tenant, ExpiresAt = later },
            new ApiKey { TenantId = tenant, ExpiresAt = now },
            new ApiKey { TenantId = tenant, RevokedAt = now },
            new ApiKey { TenantId = tenant, IsDeleted = true },
            new ApiKey { TenantId = other }
        );
        await identity.SaveChangesAsync();
        await keys.SaveChangesAsync();
        identity.ChangeTracker.Clear();
        keys.ChangeTracker.Clear();

        var usage = new TenantCredentialUsage(
            user,
            new ActiveApiKeyCountReader(keys),
            new ActivePersonalTokenCountReader(identity)
        );
        Assert.Equal(4, await usage.ReadAsync(tenant, now, default));
        Assert.Equal(1, await usage.ReadAsync(tenant, later, default));
        Assert.Null(await usage.ReadAsync(other, now, default));
        Assert.Null(await usage.ReadAsync(Guid.Empty, now, default));
        Assert.Empty(identity.ChangeTracker.Entries());
        Assert.Empty(keys.ChangeTracker.Entries());
    }
}
