using System.Net;
using System.Text;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Features;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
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
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    [InlineData("-1", -1)]
    [InlineData("invalid", null)]
    public async Task InternalCredentialLimitUsesCurrentOwnerGrantInsteadOfCachedLimit(
        string raw,
        int? expected
    )
    {
        var tenant = Guid.NewGuid();
        const string name = ITenantCredentialLimitSource.FeatureName;
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memory, NullLogger<FeatureCache>.Instance);
        cache.Set(tenant, new() { [name] = "5" });
        var feature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = name,
            ValueType = FeatureValueType.Numeric,
        };
        var catalog = Substitute.For<IFeatureRepository>();
        catalog.GetByNameAsync(name, default).Returns(feature);
        var overrides = Substitute.For<IFeatureOverrideRepository>();
        overrides.GetByTenantAndFeatureAsync(tenant, feature.Id, false, default)
            .Returns(new TenantFeatureOverride { TenantId = tenant, FeatureId = feature.Id, Value = raw });
        using var provider = new ServiceCollection()
            .AddSingleton(catalog)
            .AddSingleton(overrides)
            .BuildServiceProvider();
        var owner = new FeatureChecker(cache, provider, NullLogger<FeatureChecker>.Instance);
        var controller = new FeaturesController(Substitute.For<ISender>(), owner);

        var response = await controller.GetLimit(tenant, name, default);

        if (expected.HasValue)
            Assert.Equal(expected.Value, Assert.IsType<OkObjectResult>(response).Value);
        else
            Assert.Equal(503, Assert.IsType<StatusCodeResult>(response).StatusCode);

        feature.IsActive = false;
        var inactive = await controller.GetLimit(tenant, name, default);
        Assert.Equal(503, Assert.IsType<StatusCodeResult>(inactive).StatusCode);
    }

    [Fact]
    public async Task InternalCredentialLimitRequiresLocalAuthorityWithoutChangingOtherLimits()
    {
        var tenant = Guid.NewGuid();
        const string name = ITenantCredentialLimitSource.FeatureName;
        using var http = new HttpClient(new LimitTransport("5"))
        {
            BaseAddress = new Uri("https://entitlements.invalid/"),
        };
        IFeatureChecker[] checks = [new NoOpFeatureChecker(), new HttpFeatureChecker(http)];
        foreach (var checker in checks)
        {
            var controller = new FeaturesController(Substitute.For<ISender>(), checker);
            var denied = await controller.GetLimit(tenant, name, default);
            Assert.Equal(503, Assert.IsType<StatusCodeResult>(denied).StatusCode);
        }

        var other = Substitute.For<IFeatureChecker>();
        other.GetLimitAsync(tenant, "Other.Limit", default).Returns(9);
        var fallback = new FeaturesController(Substitute.For<ISender>(), other);
        var result = await fallback.GetLimit(tenant, "Other.Limit", default);
        Assert.Equal(9, Assert.IsType<OkObjectResult>(result).Value);
    }


    [Theory]
    [InlineData("{\"status\":\"Finite\",\"limit\":0}", "ApiKey.QuotaExceeded")]
    [InlineData("{\"status\":\"Finite\",\"limit\":2}", null)]
    [InlineData("{\"status\":\"Unlimited\",\"limit\":-1}", null)]
    [InlineData("{\"status\":\"Unlimited\",\"limit\":0}", "ApiKey.QuotaUnavailable")]
    [InlineData("{\"status\":\"Finite\",\"limit\":-1}", "ApiKey.QuotaUnavailable")]
    [InlineData("{\"status\":\"Unavailable\",\"limit\":null}", "ApiKey.QuotaUnavailable")]
    [InlineData("{\"status\":\"Unknown\",\"limit\":5}", "ApiKey.QuotaUnavailable")]
    [InlineData("0", "ApiKey.QuotaUnavailable")]
    [InlineData("-1", "ApiKey.QuotaUnavailable")]
    [InlineData("-2", "ApiKey.QuotaUnavailable")]
    [InlineData("null", "ApiKey.QuotaUnavailable")]
    [InlineData("2147483648", "ApiKey.QuotaUnavailable")]
    [InlineData("no-op", "ApiKey.QuotaUnavailable")]
    [InlineData("invalid", "ApiKey.QuotaUnavailable")]
    [InlineData("unreachable", "ApiKey.QuotaUnavailable")]
    [InlineData("timeout", "ApiKey.QuotaUnavailable")]
    [InlineData("rejected", "ApiKey.QuotaUnavailable")]
    public async Task RemoteLimitsDistinguishProvenanceUnlimitedAndZeroFromUnavailable(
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
        if (expected is not null || reply.Contains("\"Unlimited\"", StringComparison.Ordinal))
        {
            Assert.Empty(keys.ReceivedCalls());
            Assert.Empty(tokens.ReceivedCalls());
        }
    }

    [Theory]
    [InlineData("0", 200, "Finite", 0)]
    [InlineData("5", 200, "Finite", 5)]
    [InlineData("-1", 200, "Unlimited", -1)]
    [InlineData("invalid", 503, "Unavailable", null)]
    public async Task InternalProvenanceCredentialLimitEndpointReturnsTypedStatus(
        string raw,
        int expectedStatus,
        string expectedState,
        int? expectedLimit
    )
    {
        var tenant = Guid.NewGuid();
        const string name = ITenantCredentialLimitSource.FeatureName;
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memory, NullLogger<FeatureCache>.Instance);
        var feature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = name,
            ValueType = FeatureValueType.Numeric,
        };
        var catalog = Substitute.For<IFeatureRepository>();
        catalog.GetByNameAsync(name, default).Returns(feature);
        var overrides = Substitute.For<IFeatureOverrideRepository>();
        overrides
            .GetByTenantAndFeatureAsync(tenant, feature.Id, false, default)
            .Returns(
                new TenantFeatureOverride
                {
                    TenantId = tenant,
                    FeatureId = feature.Id,
                    Value = raw,
                }
            );
        using var provider = new ServiceCollection()
            .AddSingleton(catalog)
            .AddSingleton(overrides)
            .BuildServiceProvider();
        var owner = new FeatureChecker(cache, provider, NullLogger<FeatureChecker>.Instance);
        var controller = new FeaturesController(Substitute.For<ISender>(), owner);

        var response = await controller.GetCredentialLimit(tenant, default);
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(response);
        Assert.Equal(expectedStatus, objectResult.StatusCode ?? 200);
        var payload = Assert.IsType<TenantCredentialLimitResponse>(objectResult.Value);
        Assert.Equal(expectedState, payload.Status);
        Assert.Equal(expectedLimit, payload.Limit);

        // Forwarding or empty tenant must always fail closed with 503 Unavailable.
        var emptyResult = Assert.IsAssignableFrom<ObjectResult>(
            await controller.GetCredentialLimit(Guid.Empty, default)
        );
        Assert.Equal(503, emptyResult.StatusCode);

        var proxyController = new FeaturesController(
            Substitute.For<ISender>(),
            new NoOpFeatureChecker()
        );
        var proxyResult = Assert.IsAssignableFrom<ObjectResult>(
            await proxyController.GetCredentialLimit(tenant, default)
        );
        Assert.Equal(503, proxyResult.StatusCode);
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
    public async Task PersonalTokenCountIncludesOlderLiveTokenOutsideTheRecentPageForThisOwnerAndTenant()
    {
        var tenant = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new SqlServerIdentityDbContext(options, new DatabaseOptions(), user);
        var now = DateTime.UtcNow;
        var later = now.AddHours(1);

        PersonalAccessToken Token(Guid userId, Guid? tenantId, DateTime expiry) =>
            new()
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TenantId = tenantId,
                Name = "Fixture",
                TokenHash = Guid.NewGuid().ToString("N"),
                TokenPrefix = "test",
                ExpiresAtUtc = expiry,
            };

        var live = Token(owner, tenant, later);
        var revoked = Token(owner, tenant, later);
        revoked.RevokedAtUtc = now;
        var deleted = Token(owner, tenant, later);
        deleted.IsDeleted = true;
        db.PersonalAccessTokens.AddRange(
            live,
            revoked,
            deleted,
            Token(owner, tenant, now),
            Token(owner, Guid.NewGuid(), later),
            Token(owner, null, later),
            Token(Guid.NewGuid(), tenant, later)
        );
        await db.SaveChangesAsync();

        // The audit hook stamps CreatedAt on insert. Backdate the first batch afterwards.
        foreach (var token in db.PersonalAccessTokens.Local)
            token.CreatedAt = now.AddDays(-2);
        for (var i = 0; i < 50; i++)
            db.PersonalAccessTokens.Add(Token(owner, tenant, now.AddMinutes(-1)));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var repository = new SovereignAccountRepository(db);
        var page = await repository.GetPersonalAccessTokensAsync(owner, default);
        Assert.Equal(50, page.Count);
        Assert.All(page, token => Assert.True(token.ExpiresAtUtc < now));
        Assert.Equal(1, await repository.CountActivePersonalAccessTokensAsync(owner, tenant, now, default));
        Assert.Equal(0, await repository.CountActivePersonalAccessTokensAsync(owner, tenant, later, default));
        Assert.Empty(db.ChangeTracker.Entries());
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
