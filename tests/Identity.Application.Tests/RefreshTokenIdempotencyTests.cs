using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies compatibility, safety, and 409-on-duplicate semantics for <see cref="RefreshTokenCommand"/>:
/// 1. Normal refresh without Idempotency-Key executes handler without restriction (preserves token rotation).
/// 2. Duplicate refresh with identical Idempotency-Key returns HTTP 409 Conflict (idempotency.non_replayable_secret),
///    NOT HTTP 401 Unauthorized (session.invalidToken).
/// 3. Duplicate key execution never re-executes token generation or leaks plain credentials in cached snapshot.
/// </summary>
public sealed class RefreshTokenIdempotencyTests
{
    private sealed class InMemoryMockCacheService : ICacheService
    {
        public readonly Dictionary<string, object> Store = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class
        {
            if (Store.TryGetValue(key, out var val) && val is T typed)
                return Task.FromResult<T?>(typed);
            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            Store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (Store.ContainsKey(key))
                return Task.FromResult(false);
            Store[key] = value;
            return Task.FromResult(true);
        }

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => Task.FromResult(value);

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult<long?>(null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            Store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => factory();

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(Store.ContainsKey(key));
    }

    private static IServiceProvider BuildServiceProvider(
        ICacheService cache,
        IIdempotencyContext ctx
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton(cache);
        services.AddSingleton(ctx);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task RefreshToken_Without_IdempotencyKey_Executes_Handler_Without_Interference()
    {
        var cache = new InMemoryMockCacheService();
        var ctx = new IdempotencyContext();
        var provider = BuildServiceProvider(cache, ctx);

        var behavior = new IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>(
            provider,
            NullLogger<IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>>.Instance
        );

        var handlerExecutionCount = 0;
        var command = new RefreshTokenCommand("valid-refresh-token-123", "Chrome", "127.0.0.1")
        {
            IdempotencyKey = null,
        };

        var response = await behavior.Handle(
            command,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(
                    Result<TokenResponse>.Success(
                        new TokenResponse(
                            "fresh-access-token",
                            "new-rotated-refresh-token",
                            DateTime.UtcNow.AddHours(1)
                        )
                    )
                );
            },
            CancellationToken.None
        );

        response.IsSuccess.Should().BeTrue();
        response.Value.AccessToken.Should().Be("fresh-access-token");
        handlerExecutionCount.Should().Be(1);

        // No receipt stored in cache when no key is provided
        cache.Store.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshToken_With_Duplicate_Key_Returns_409Conflict_Not_401Unauthorized()
    {
        var cache = new InMemoryMockCacheService();
        var ctx = new IdempotencyContext();
        var testKey = $"refresh-test-key-{Guid.NewGuid():N}";
        ctx.SetIdempotencyKey(testKey);
        var provider = BuildServiceProvider(cache, ctx);

        var behavior = new IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>(
            provider,
            NullLogger<IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>>.Instance
        );

        var handlerExecutionCount = 0;
        var command = new RefreshTokenCommand("valid-refresh-token-123", "Chrome", "127.0.0.1")
        {
            IdempotencyKey = testKey,
        };

        // First call: executes handler and issues tokens
        var firstResponse = await behavior.Handle(
            command,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(
                    Result<TokenResponse>.Success(
                        new TokenResponse(
                            "fresh-access-token",
                            "new-rotated-refresh-token",
                            DateTime.UtcNow.AddHours(1)
                        )
                    )
                );
            },
            CancellationToken.None
        );

        firstResponse.IsSuccess.Should().BeTrue();
        handlerExecutionCount.Should().Be(1);

        // Assert receipt stored has NULL snapshot (never caches secrets) and IsNonReplayableSecret == true
        var receipt = cache.Store.Values.OfType<PipelineIdempotencyReceipt>().FirstOrDefault();
        receipt.Should().NotBeNull();
        receipt!.SnapshotJson.Should().BeNull();
        receipt.IsNonReplayableSecret.Should().BeTrue();

        // Second call with IDENTICAL key and payload:
        // MUST return 409 Conflict (idempotency.non_replayable_secret), NEVER 401 Unauthorized
        var secondCtx = new IdempotencyContext();
        secondCtx.SetIdempotencyKey(testKey);
        var secondProvider = BuildServiceProvider(cache, secondCtx);
        var secondBehavior = new IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>(
            secondProvider,
            NullLogger<IdempotencyBehavior<RefreshTokenCommand, Result<TokenResponse>>>.Instance
        );

        var secondResponse = await secondBehavior.Handle(
            command,
            () =>
            {
                handlerExecutionCount++;
                return Task.FromResult(
                    Result<TokenResponse>.Success(
                        new TokenResponse(
                            "should-never-be-issued",
                            "should-never-be-issued",
                            DateTime.UtcNow.AddHours(1)
                        )
                    )
                );
            },
            CancellationToken.None
        );

        // Verification 1: Handler was NOT re-executed
        handlerExecutionCount.Should().Be(1);

        // Verification 2: Return code is 409 Conflict, NOT 401 Unauthorized
        secondResponse.IsFailure.Should().BeTrue();
        secondResponse.Error.Type.Should().Be(ErrorType.Conflict);
        secondResponse.Error.Code.Should().Be("idempotency.non_replayable_secret");
        secondResponse.Error.Code.Should().NotBe("session.invalidToken");
        secondResponse.Error.Code.Should().NotBe("session.revoked");

        // Verification 3: Replay header marked true
        secondCtx.IsReplay.Should().BeTrue();
    }
}
