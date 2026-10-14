using System.Security.Claims;
using API.Middleware;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StackExchange.Redis;

namespace API.UnitTests.Middleware;

public sealed class ReplayProtectionMiddlewareAtomicNonceTests
{
    [Fact]
    public async Task Concurrent_authenticated_requests_with_same_nonce_allow_only_one_request_through()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryCacheService(memory, NullLogger<MemoryCacheService>.Instance);
        var passedRequests = 0;
        var middleware = new ReplayProtectionMiddleware(
            _ =>
            {
                Interlocked.Increment(ref passedRequests);
                return Task.CompletedTask;
            },
            NullLogger<ReplayProtectionMiddleware>.Instance);
        var nonce = Guid.NewGuid().ToString("D");
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

        var contexts = Enumerable.Range(0, 32)
            .Select(_ => CreateAuthenticatedMutation(nonce, timestamp))
            .ToArray();

        await Task.WhenAll(contexts.Select(context => middleware.InvokeAsync(context, cache)));

        Assert.Equal(1, passedRequests);
        Assert.Single(contexts, context => context.Response.StatusCode == StatusCodes.Status200OK);
        Assert.Equal(31, contexts.Count(context => context.Response.StatusCode == StatusCodes.Status409Conflict));
    }

    [Fact]
    public async Task Redis_cache_uses_expiring_set_if_absent_for_atomic_claim()
    {
        var connection = Substitute.For<IConnectionMultiplexer>();
        var database = Substitute.For<IDatabase>();
        connection.GetDatabase().Returns(database);
        var cache = new RedisCacheService(
            Substitute.For<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(),
            connection,
            NullLogger<RedisCacheService>.Instance);
        var ttl = TimeSpan.FromMinutes(10);

        await cache.TryAddAsync("replay-nonce:test", "1", ttl);

        await database.Received(1).StringSetAsync(
            "replay-nonce:test",
            "\"1\"",
            ttl,
            When.NotExists,
            CommandFlags.None);
    }

    private static DefaultHttpContext CreateAuthenticatedMutation(string nonce, string timestamp)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/v1/test-mutation";
        context.Request.Headers["X-Request-Timestamp"] = timestamp;
        context.Request.Headers["X-Request-Nonce"] = nonce;
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test"));
        return context;
    }
}
