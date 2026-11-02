using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Security;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Core.Application.Tests;

[GdprRetention(365, AnonymizePii = true)]
file sealed class SampleGdprEntity;

file sealed class InMemoryTestCacheService : ICacheService
{
    private readonly Dictionary<string, object?> _store = new();

    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
        => Task.FromResult(_store.TryGetValue(key, out var val) ? val as T : null);

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default) where T : class
    {
        _store[key] = value;
        return Task.CompletedTask;
    }

    public Task<bool> TryAddAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default) where T : class
    {
        if (_store.ContainsKey(key)) return Task.FromResult(false);
        _store[key] = value;
        return Task.FromResult(true);
    }

    public Task<long> SetMaxAsync(string key, long value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        var current = _store.TryGetValue(key, out var existing) && existing is long number ? number : (long?)null;
        var maximum = current.HasValue ? Math.Max(current.Value, value) : value;
        _store[key] = maximum;
        return Task.FromResult(maximum);
    }

    public Task<long?> GetLongAsync(string key, CancellationToken ct = default)
        => Task.FromResult(_store.TryGetValue(key, out var value) && value is long number ? (long?)number : null);

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _store.Remove(key);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        foreach (var k in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _store.Remove(k);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct = default)
        => Task.FromResult(_store.ContainsKey(key));

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken ct = default) where T : class
    {
        if (_store.TryGetValue(key, out var val) && val is T existing) return existing;
        var created = await factory();
        _store[key] = created;
        return created;
    }
}

public sealed class SubProjectFCapabilitiesTests
{
    [Fact]
    public void GdprRetentionAttribute_supports_named_AnonymizePii_property()
    {
        var attr = (GdprRetentionAttribute?)Attribute.GetCustomAttribute(
            typeof(SampleGdprEntity), typeof(GdprRetentionAttribute));
        Assert.NotNull(attr);
        Assert.Equal(365, attr.Days);
        Assert.True(attr.AnonymizePii);
    }

    [Fact]
    public async Task SequenceGenerator_supports_zero_pad_seq_and_rand_tokens()
    {
        var cache = new InMemoryTestCacheService();
        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAsyncDisposable>());

        var generator = new SequenceGenerator(cache, distributedLock);

        var first = await generator.NextAsync("PurchaseOrder", "PO-{YYYY}-{0000}");
        var second = await generator.NextAsync("PurchaseOrder", "PO-{YYYY}-{SEQ:4}");
        var randToken = await generator.NextAsync("Invoice", "INV-{SEQ}-{RAND:6}");

        Assert.Matches(@"^PO-\d{4}-0001$", first);
        Assert.Matches(@"^PO-\d{4}-0002$", second);
        Assert.Matches(@"^INV-0001-[A-Z0-9]{6}$", randToken);
    }

    [Fact]
    public async Task IdempotentEndpoint_replays_same_payload_and_rejects_different_payload_with_422()
    {
        var cache = new InMemoryTestCacheService();
        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAsyncDisposable>());

        var services = new ServiceCollection();
        services.AddSingleton<ICacheService>(cache);
        services.AddSingleton(distributedLock);
        using var provider = services.BuildServiceProvider();

        var filter = new IdempotentEndpointAttribute(ttlMinutes: 60);

        // 1. Initial POST with key "key-1" and payload {"amount":100}
        var ctx1 = CreateActionExecutingContext(provider, "key-1", new { amount = 100 });
        var executedCount = 0;
        await filter.OnActionExecutionAsync(ctx1, () =>
        {
            executedCount++;
            var executed = new ActionExecutedContext(ctx1, [], new object())
            {
                Result = new ObjectResult(new { id = "po-1" }) { StatusCode = 201 }
            };
            return Task.FromResult(executed);
        });
        Assert.Equal(1, executedCount);

        // 2. Replay with same key "key-1" and identical payload {"amount":100} -> cached 201 result, handler not re-executed
        var ctx2 = CreateActionExecutingContext(provider, "key-1", new { amount = 100 });
        await filter.OnActionExecutionAsync(ctx2, () =>
        {
            executedCount++;
            throw new InvalidOperationException("Should not execute handler on idempotent replay");
        });
        Assert.Equal(1, executedCount);
        var replayResult = Assert.IsType<ObjectResult>(ctx2.Result);
        Assert.Equal(201, replayResult.StatusCode);

        // 3. Replay with same key "key-1" and DIFFERENT payload {"amount":999} -> 422 UnprocessableEntity
        var ctx3 = CreateActionExecutingContext(provider, "key-1", new { amount = 999 });
        await filter.OnActionExecutionAsync(ctx3, () =>
        {
            executedCount++;
            throw new InvalidOperationException("Should not execute handler on conflicting payload");
        });
        Assert.Equal(1, executedCount);
        Assert.IsType<UnprocessableEntityObjectResult>(ctx3.Result);
    }

    private static ActionExecutingContext CreateActionExecutingContext(
        IServiceProvider services, string idempotencyKey, object requestDto)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services
        };
        httpContext.Request.Method = "POST";
        httpContext.Request.Path = "/api/v1/purchase-orders";
        httpContext.Request.Headers["Idempotency-Key"] = idempotencyKey;

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var args = new Dictionary<string, object?> { ["request"] = requestDto };
        return new ActionExecutingContext(actionContext, [], args, new object());
    }
}
