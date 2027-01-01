using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Locking;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Integrations.Infrastructure;
using Integrations.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace API.UnitTests.Security;

public sealed class ApiKeyLifecycleTests
{
    [Theory]
    [InlineData(100, 2, 4L, 5L, "X-Quota-Limit")]
    [InlineData(100, 2, null, 3L, "X-Quota-Limit")]
    [InlineData(0, 2, null, 0L, "X-RateLimit-Limit")]
    [InlineData(0, 2, 4L, 4L, "X-RateLimit-Limit")]
    [InlineData(0, null, null, 0L, "X-RateLimit-Limit")]
    [InlineData(100, 2, null, 3L, "X-Quota-Limit", 15, 1382401)]
    [InlineData(0, 2, null, 0L, "X-RateLimit-Limit", 15, 1)]
    [InlineData(100, 2, 9223372036854775807L, long.MaxValue, "X-Quota-Limit")]
    public async Task ProtectiveRejectionsPreserveQuotaWhileQuotaRejectionsCountOnce(
        int minuteLimit,
        int? quota,
        long? presetMonthHits,
        long expectedMonthHits,
        string limitHeader,
        int day = 31,
        int retrySeconds = 1
    )
    {
        var tenantId = Guid.NewGuid();
        // The UTC minute and quota reset coincide only on the last day.
        var now = new DateTime(2025, 12, day, 23, 59, 59, 750, DateTimeKind.Utc);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(now));
        var counterStore = new SeededApiKeyCounterStore(clock);
        await using var services = BuildProvider(
            tenantId,
            configure: s =>
            {
                s.AddSingleton(clock);
                s.AddSingleton<IApiKeyCounterStore>(counterStore);
            }
        );
        var credential = await CreateRestrictedKeyAsync(services, tenantId);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var key = await db.ApiKeys.SingleAsync();
        key.RateLimitPerMinute = minuteLimit;
        key.MonthlyQuota = quota;
        key.ExpiresAt = now.AddDays(1);
        // Pre-auth reads ignore query filters. A mismatched tenant and 429s must still be excluded.
        var otherTenant = Guid.NewGuid();
        foreach (var (owner, at, status) in new[]
        {
            (tenantId, now, 200),
            (tenantId, now, 200),
            (tenantId, now, 429),
            (tenantId, now.AddMonths(-1), 200),
            (otherTenant, now, 200),
        })
        {
            db.ApiKeyUsageLogs.Add(new ApiKeyUsageLog
            {
                Id = Guid.NewGuid(),
                ApiKeyId = key.Id,
                TenantId = owner,
                RequestedAt = at,
                StatusCode = status,
                Method = "GET",
                Endpoint = "/test",
            });
        }
        await db.SaveChangesAsync();

        var month = Integrations.Domain.Services.ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay)
            .CacheKey(key.Id);
        if (presetMonthHits.HasValue)
            counterStore.Seed(month, presetMonthHits.Value);

        var context = CreateRequest(scope.ServiceProvider, credential);
        var middleware = new ApiKeyUsageMiddleware(_ => throw new InvalidOperationException(), services);
        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        context.Response.Headers.ContainsKey(limitHeader).Should().BeTrue();
        context.Response.Headers.RetryAfter.ToString()
            .Should()
            .Be(retrySeconds.ToString(CultureInfo.InvariantCulture));
        counterStore.GetOrDefault(month).Should().Be(expectedMonthHits);
    }

    [Theory]
    [InlineData(11, 15, 12L, true)]
    [InlineData(11, 15, 13L, false)]
    [InlineData(int.MaxValue, 100, 4294967294L, true)]
    [InlineData(int.MaxValue, 100, 4294967295L, false)]
    [InlineData(0, 100, 1L, false)]
    public async Task MinuteLimitIncludesOnlyWholeBurstRequests(
        int limit,
        int burst,
        long requestNumber,
        bool allowed
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var transport = new IdentityPermissionTransport(creatorId);
        using var client = new HttpClient(transport)
        {
            BaseAddress = new Uri("https://identity.invalid/"),
        };
        var counterStore = new SeededApiKeyCounterStore(TimeProvider.System, requestNumber - 1);
        await using var services = BuildSplitHost(
            tenantId,
            creatorId,
            client,
            counterStore
        );
        var credential = await CreateRestrictedKeyAsync(services, tenantId);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            var key = await db.ApiKeys.SingleAsync();
            key.RateLimitPerMinute = limit;
            key.BurstAllowancePercent = burst;
            await db.SaveChangesAsync();
        }

        if (allowed)
        {
            await VerifyInitialDispatchAsync(services, credential, transport);
            return;
        }

        await using var next = services.CreateAsyncScope();
        var context = CreateRequest(next.ServiceProvider, credential);
        var middleware = new ApiKeyUsageMiddleware(_ => throw new InvalidOperationException(), services);
        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        context.Response.Headers.RetryAfter.ToString().Should().NotBeEmpty();
        transport.PermissionReads.Should().Be(0);
    }

    private sealed class SeededApiKeyCounterStore(
        TimeProvider clock,
        long defaultFixedWindowStart = 0
    ) : IApiKeyCounterStore
    {
        private readonly Dictionary<string, long> _values = new(StringComparer.Ordinal);
        private readonly Lock _gate = new();

        public void Seed(string key, long value)
        {
            lock (_gate)
                _values[key] = value;
        }

        public long GetOrDefault(string key)
        {
            lock (_gate)
                return _values.GetValueOrDefault(key);
        }

        public Task<long> IncrementFixedWindowAsync(
            string key,
            TimeSpan ttl,
            CancellationToken ct = default
        )
        {
            _ = clock;
            lock (_gate)
            {
                var current = _values.TryGetValue(key, out var existing)
                    ? existing
                    : defaultFixedWindowStart;
                var next = current == long.MaxValue ? long.MaxValue : current + 1;
                _values[key] = next;
                return Task.FromResult(next);
            }
        }

        public async Task<long> IncrementMonthlyQuotaAsync(
            string key,
            TimeSpan ttl,
            Func<CancellationToken, Task<long>> baselineFactory,
            CancellationToken ct = default
        )
        {
            long? existing;
            lock (_gate)
                existing = _values.TryGetValue(key, out var val) ? val : null;

            var current = existing ?? Math.Max(0L, await baselineFactory(ct));
            var next = current == long.MaxValue ? long.MaxValue : current + 1;
            lock (_gate)
                _values[key] = next;
            return next;
        }

        public Task<long> IncrementMetricCounterAsync(
            string key,
            long baseline,
            TimeSpan? ttl = null,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                var current = _values.TryGetValue(key, out var val) ? val : Math.Max(0L, baseline);
                var next = current == long.MaxValue ? long.MaxValue : current + 1;
                _values[key] = next;
                return Task.FromResult(next);
            }
        }

        public Task<long> IncrementMetricCounterAsync(
            string key,
            Func<CancellationToken, Task<long>> baselineFactory,
            TimeSpan? ttl = null,
            CancellationToken ct = default
        ) => IncrementMonthlyQuotaAsync(key, ttl ?? TimeSpan.FromDays(30), baselineFactory, ct);

        public Task<long?> GetAsync(string key, CancellationToken ct = default)
        {
            lock (_gate)
                return Task.FromResult(
                    _values.TryGetValue(key, out var val) && val >= 0 ? (long?)val : null
                );
        }

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            lock (_gate)
                _values.Remove(key);
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData("2001:0DB8:0:0:0:0:0:1", "2001:db8::1", true)]
    [InlineData("192.0.2.7, 2001:DB8::1", "2001:db8::1", true)]
    [InlineData("2001:db8::1", "2001:db8::2", false)]
    [InlineData("192.0.2.7", "::ffff:192.0.2.7", false)]
    [InlineData("192.0.2.7/25", "192.0.2.127", true)]
    [InlineData("192.0.2.7/25", "192.0.2.128", false)]
    [InlineData("2001:db8::/65", "2001:db8:0:0:7fff::1", true)]
    [InlineData("2001:db8::/65", "2001:db8:0:0:8000::1", false)]
    [InlineData("2001:db8::1/128", "2001:db8::1", true)]
    [InlineData("0.0.0.0/0", "2001:db8::1", false)]
    [InlineData("192.0.2.0/-1", "192.0.2.7", false)]
    [InlineData("192.0.2.0/33", "192.0.2.7", false)]
    [InlineData("2001:db8::/129", "2001:db8::1", false)]
    [InlineData("192.0.2.7,invalid", "192.0.2.7", false)]
    [InlineData("192.0.2.7,192.0.2.7", "192.0.2.7", false)]
    [InlineData("192.0.2.7", null, false)]
    public async Task AddressRestrictionsUseValidatedSameFamilyAddressesBeforeCreatorLookup(
        string storedList,
        string? remote,
        bool allowed
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var transport = new IdentityPermissionTransport(creatorId);
        using var client = new HttpClient(transport)
        {
            BaseAddress = new Uri("https://identity.invalid/"),
        };
        await using var services = BuildSplitHost(tenantId, creatorId, client);
        // Call the handler directly to cover stored values predating write validation.
        var credential = await CreateRestrictedKeyAsync(services, tenantId, ipWhitelist: storedList);
        await using var scope = services.CreateAsyncScope();
        var context = CreateRequest(scope.ServiceProvider, credential);
        context.Connection.RemoteIpAddress = remote is null ? null : IPAddress.Parse(remote);
        // Stop at downstream entry before the background usage writer starts.
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));
        if (allowed)
        {
            ReferenceEquals(reached, stop).Should().BeTrue();
            context.User.Identity!.IsAuthenticated.Should().BeTrue();
            transport.PermissionReads.Should().Be(1);
        }
        else
        {
            reached.Should().BeNull();
            context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            context.User.Identity!.IsAuthenticated.Should().BeFalse();
            transport.PermissionReads.Should().Be(0);
            scope.ServiceProvider.GetRequiredService<ICacheService>().ReceivedCalls().Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetirementCommittedBeforeRotationSavePreventsIssuance(bool delete)
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        var original = await CreateRestrictedKeyAsync(services, tenantId);
        await using var rotation = services.CreateAsyncScope();
        var provider = rotation.ServiceProvider;
        var db = provider.GetRequiredService<IntegrationsDbContext>();
        var before = await db.ApiKeys.AsNoTracking().SingleAsync();
        var unit = provider.GetRequiredService<IIntegrationsUnitOfWork>();

        // Pause after the active key was loaded, and commit retirement from a separate scope.
        var boundary = Substitute.For<IIntegrationsUnitOfWork>();
        boundary
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var ct = call.Arg<CancellationToken>();
                await using var other = services.CreateAsyncScope();
                if (delete)
                {
                    var handler = ActivatorUtilities.CreateInstance<DeleteApiKeyCommandHandler>(
                        other.ServiceProvider
                    );
                    var result = await handler.Handle(new DeleteApiKeyCommand(original.Id, tenantId), ct);
                    result.IsSuccess.Should().BeTrue();
                }
                else
                {
                    var handler = ActivatorUtilities.CreateInstance<RevokeApiKeyCommandHandler>(
                        other.ServiceProvider
                    );
                    var result = await handler.Handle(new RevokeApiKeyCommand(tenantId, original.Id), ct);
                    result.IsSuccess.Should().BeTrue();
                }

                return await unit.SaveChangesAsync(ct);
            });

        var rotationResult = await SendAtSaveBoundaryAsync(
            provider,
            boundary,
            new RotateApiKeyCommand(original.Id, tenantId)
        );
        await boundary.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        VerifyConcurrencyConflict(rotationResult);
        (rotationResult.ValueOrDefault is null).Should().BeTrue();

        await using var check = services.CreateAsyncScope();
        var persisted = await check.ServiceProvider.GetRequiredService<IntegrationsDbContext>()
            .ApiKeys.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(k => k.TenantId == tenantId && k.Id == before.Id);
        persisted.IsDeleted.Should().Be(delete);
        persisted.IsRevoked.Should().Be(!delete);
        // Keep both credential fingerprints out of assertion diagnostics.
        string.Equals(before.KeyHash, persisted.KeyHash, StringComparison.Ordinal).Should().BeTrue();
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
    }

    [Fact]
    public async Task ConcurrentNarrowingCannotRestoreARemovedScope()
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        const string initial = "apikeys.view,webhooks.view";
        var original = await CreateRestrictedKeyAsync(services, tenantId, initial);
        var change = new UpdateApiKeyCommand(
            original.Id,
            tenantId,
            Name: null,
            Description: null,
            Scopes: "webhooks.view",
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: null,
            ChangedByUserId: Guid.NewGuid().ToString(),
            ChangedByUserName: "Scope editor"
        );

        // Both edits are valid subsets of the initially loaded grant, but not of each other.
        await using var stale = services.CreateAsyncScope();
        var provider = stale.ServiceProvider;
        var unit = provider.GetRequiredService<IIntegrationsUnitOfWork>();
        var boundary = Substitute.For<IIntegrationsUnitOfWork>();
        boundary
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var ct = call.Arg<CancellationToken>();
                await using var other = services.CreateAsyncScope();
                var update = ActivatorUtilities.CreateInstance<UpdateApiKeyCommandHandler>(
                    other.ServiceProvider
                );
                var committed = await update.Handle(change with { Scopes = "apikeys.view" }, ct);
                committed.IsSuccess.Should().BeTrue();
                return await unit.SaveChangesAsync(ct);
            });

        var result = await SendAtSaveBoundaryAsync(provider, boundary, change);
        await boundary.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        VerifyConcurrencyConflict(result);

        await using var check = services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var scopes = await db.ApiKeys.AsNoTracking().Select(key => key.Scopes).SingleAsync();
        scopes.Should().Be("apikeys.view");
    }

    [Fact]
    public async Task RotationCommittedBeforeMetadataSaveRejectsStaleEdit()
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        var original = await CreateRestrictedKeyAsync(services, tenantId);
        var change = new UpdateApiKeyCommand(
            original.Id,
            tenantId,
            Name: "Stale name",
            Description: null,
            Scopes: null,
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: null,
            ChangedByUserId: Guid.NewGuid().ToString(),
            ChangedByUserName: "Metadata editor"
        );

        var (stale, winner) = await CommitRotationBeforeSaveAsync(services, tenantId, original.Id, change);
        VerifyConcurrencyConflict(stale);
        await using var check = services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var name = await db.ApiKeys.AsNoTracking().Select(key => key.Name).SingleAsync();
        name.Should().NotBe(change.Name);
        winner.Id.Should().Be(original.Id);
    }

    [Fact]
    public async Task ConcurrentRotationCannotReplaceTheCommittedCredential()
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        var original = await CreateRestrictedKeyAsync(services, tenantId, "apikeys.view,webhooks.view");
        var expiry = await VerifyAuthorizedDispatchAsync(services, original, tenantId);

        var (losing, winner) = await CommitRotationBeforeSaveAsync(
            services,
            tenantId,
            original.Id,
            new RotateApiKeyCommand(original.Id, tenantId)
        );

        VerifyConcurrencyConflict(losing);
        (losing.ValueOrDefault is null).Should().BeTrue();
        winner.Id.Should().Be(original.Id);
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
        var rotatedExpiry = await VerifyAuthorizedDispatchAsync(services, winner, tenantId);
        rotatedExpiry.Should().Be(expiry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RotationCommittedBeforeRetirementRequiresFreshRevocation(bool delete)
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        var original = await CreateRestrictedKeyAsync(services, tenantId, "apikeys.view,webhooks.view");
        IRequest<Result> retirement = delete
            ? new DeleteApiKeyCommand(original.Id, tenantId)
            : new RevokeApiKeyCommand(tenantId, original.Id);

        var (stale, winner) = await CommitRotationBeforeSaveAsync(
            services,
            tenantId,
            original.Id,
            retirement
        );

        VerifyConcurrencyConflict(stale);
        winner.Id.Should().Be(original.Id);
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
        await VerifyAuthorizedDispatchAsync(services, winner, tenantId);

        // Only a new, explicit command against the current row can confirm retirement.
        await using (var fresh = services.CreateAsyncScope())
        {
            var revoke = ActivatorUtilities.CreateInstance<RevokeApiKeyCommandHandler>(
                fresh.ServiceProvider
            );
            var result = await revoke.Handle(
                new RevokeApiKeyCommand(tenantId, winner.Id),
                CancellationToken.None
            );
            result.IsSuccess.Should().BeTrue();
        }

        await VerifyDenialAsync(services, winner, StatusCodes.Status401Unauthorized, "192.0.2.1");
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
    }

    private static void VerifyConcurrencyConflict(Result result)
    {
        result.IsSuccess.Should().BeFalse();
        var response = ErrorResponse.FromError(result.Error);
        response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        response.ErrorCode.Should().Be(ErrorCodes.ConcurrencyConflict);
        // Compare as a boolean so unexpected provider details stay out of diagnostics.
        (response.Message == "The entity was modified or deleted by another operation.")
            .Should().BeTrue();
    }

    private static async Task<(TResult Stale, CreateApiKeyResult Winner)> CommitRotationBeforeSaveAsync<TResult>(
        ServiceProvider services,
        Guid tenantId,
        string keyId,
        IRequest<TResult> staleCommand
    )
        where TResult : Result
    {
        await using var stale = services.CreateAsyncScope();
        var provider = stale.ServiceProvider;
        var unit = provider.GetRequiredService<IIntegrationsUnitOfWork>();
        var boundary = Substitute.For<IIntegrationsUnitOfWork>();
        CreateApiKeyResult? winner = null;
        // Both handlers read the original credential. Commit the other rotation first.
        boundary
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var ct = call.Arg<CancellationToken>();
                await using var other = services.CreateAsyncScope();
                var rotate = ActivatorUtilities.CreateInstance<RotateApiKeyCommandHandler>(
                    other.ServiceProvider
                );
                var committed = await rotate.Handle(new RotateApiKeyCommand(keyId, tenantId), ct);
                committed.IsSuccess.Should().BeTrue();
                winner = committed.Value;
                return await unit.SaveChangesAsync(ct);
            });

        var result = await SendAtSaveBoundaryAsync(provider, boundary, staleCommand);
        await boundary.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        (winner is not null).Should().BeTrue();
        return (result, winner!);
    }

    private static async Task<TResult> SendAtSaveBoundaryAsync<TResult>(
        IServiceProvider provider,
        IIntegrationsUnitOfWork boundary,
        IRequest<TResult> command
    )
        where TResult : Result
    {
        var pipeline = new ServiceCollection();
        pipeline.AddLogging();
        pipeline.AddAstraFlowMediator(typeof(RotateApiKeyCommandHandler));
        pipeline.AddScoped(typeof(IRequestExceptionHandler<,,>), typeof(DomainExceptionHandler<,,>));
        pipeline.AddSingleton(provider.GetRequiredService<IRepository<ApiKey, Guid>>());
        pipeline.AddSingleton(provider.GetRequiredService<IRepository<ApiKeyUsageLog, Guid>>());
        pipeline.AddSingleton(provider.GetRequiredService<IRepository<ApiKeyDailyStats, Guid>>());
        pipeline.AddSingleton(provider.GetRequiredService<IRepository<ApiKeyScopeChangeLog, Guid>>());
        pipeline.AddSingleton(provider.GetRequiredService<IApiKeyReadRepository>());
        pipeline.AddSingleton(provider.GetRequiredService<IIdEncryptionService>());
        pipeline.AddSingleton(boundary);
        await using var mediator = pipeline.BuildServiceProvider();
        return await mediator.GetRequiredService<ISender>().Send(command);
    }

    [Fact]
    public async Task RotationAndRevocationRetireCredentialsAcrossRequestScopes()
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildCreatorHost(tenantId, CreateKeyReader(tenantId));
        var original = await CreateRestrictedKeyAsync(services, tenantId, "apikeys.view,webhooks.view");
        var expiry = await VerifyAuthorizedDispatchAsync(services, original, tenantId);

        // The caller is outside the allowed IP range. Only an active credential
        // reaches that check. An unknown or retired credential must stop earlier.
        await VerifyDenialAsync(services, original, StatusCodes.Status403Forbidden);

        CreateApiKeyResult replacement;
        await using (var scope = services.CreateAsyncScope())
        {
            var rotate = ActivatorUtilities.CreateInstance<RotateApiKeyCommandHandler>(
                scope.ServiceProvider
            );
            var result = await rotate.Handle(
                new RotateApiKeyCommand(original.Id, tenantId),
                CancellationToken.None
            );
            result.IsSuccess.Should().BeTrue();
            replacement = result.Value;
            replacement.Id.Should().Be(original.Id);
        }

        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized);
        await VerifyDenialAsync(services, replacement, StatusCodes.Status403Forbidden);
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
        var rotatedExpiry = await VerifyAuthorizedDispatchAsync(services, replacement, tenantId);
        rotatedExpiry.Should().Be(expiry);

        await using (var scope = services.CreateAsyncScope())
        {
            var revoke = ActivatorUtilities.CreateInstance<RevokeApiKeyCommandHandler>(
                scope.ServiceProvider
            );
            var result = await revoke.Handle(
                new RevokeApiKeyCommand(tenantId, replacement.Id),
                CancellationToken.None
            );
            result.IsSuccess.Should().BeTrue();
        }

        await VerifyDenialAsync(services, replacement, StatusCodes.Status401Unauthorized, "192.0.2.1");
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized, "192.0.2.1");
        await VerifyDenialAsync(services, replacement, StatusCodes.Status401Unauthorized);
        await VerifyDenialAsync(services, original, StatusCodes.Status401Unauthorized);
    }

    [Theory]
    [InlineData(true, StatusCodes.Status401Unauthorized)]
    [InlineData(false, StatusCodes.Status403Forbidden)]
    public async Task CurrentCreatorAuthorityOverridesCachedPermissionsOnTheNextRequest(
        bool deactivateCreator,
        int expectedStatus
    )
    {
        var tenantId = Guid.NewGuid();
        var creator = CreateKeyReader(tenantId);
        await using var services = BuildCreatorHost(tenantId, creator);
        var users = services.GetRequiredService<IUserRepository>();
        var tenants = services.GetRequiredService<ITenantRepository>();
        var permissions = services.GetRequiredService<IUserPermissionCache>();
        // Keep the earlier grant available to the fallback cache across both requests.
        permissions
            .GetPermissionsAsync(creator.Id, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string> { "apikeys.view" });
        var credential = await CreateRestrictedKeyAsync(services, tenantId);

        // Stop at downstream entry, before the unsupervised usage writer starts.
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        await using (var first = services.CreateAsyncScope())
        {
            var context = CreateRequest(first.ServiceProvider, credential);
            var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));
            ReferenceEquals(reached, stop).Should().BeTrue();
            permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
            context.Items
                .TryGetValue(ApiKeyRequestItemKeys.EffectiveSecurityContext, out var stored)
                .Should()
                .BeTrue();
            var effective = Assert.IsType<ApiKeyEffectiveSecurityContext>(stored);
            effective.ApiKeyId.Should().Be(Guid.Parse(credential.Id));
            effective.TenantId.Should().Be(tenantId);
            effective.Permissions.Count.Should().Be(1);
            effective.Permissions.Contains("apikeys.view").Should().BeTrue();
        }

        if (deactivateCreator)
            creator.IsActive = false;
        else
            creator.UserRoles.Clear();

        permissions.ClearReceivedCalls();
        await using var second = services.CreateAsyncScope();
        var denied = CreateRequest(second.ServiceProvider, credential);
        await middleware.InvokeAsync(denied);
        denied.Response.StatusCode.Should().Be(expectedStatus);
        denied.User.Identity!.IsAuthenticated.Should().BeFalse();
        denied.Items.ContainsKey(ApiKeyRequestItemKeys.EffectiveSecurityContext).Should().BeFalse();
        permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        await permissions.DidNotReceiveWithAnyArgs().GetPermissionsAsync(default);
        await users.Received(2).GetWithRolesAsync(creator.Id, Arg.Any<CancellationToken>());
        await tenants.Received(2).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, StatusCodes.Status403Forbidden)]
    [InlineData(false, StatusCodes.Status403Forbidden)]
    public async Task SplitHostRechecksCreatorPermissionsBeforeTheNextRequest(
        bool removeAll,
        int expectedStatus
    )
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var transport = new IdentityPermissionTransport(creatorId);
        using var client = new HttpClient(transport)
        {
            BaseAddress = new Uri("https://identity.invalid/"),
        };
        await using var services = BuildSplitHost(tenantId, creatorId, client);
        var credential = await CreateRestrictedKeyAsync(services, tenantId);

        var middleware = await VerifyInitialDispatchAsync(services, credential, transport);

        transport.Permissions = removeAll ? [] : ["webhooks.view"];
        await using var second = services.CreateAsyncScope();
        var denied = CreateRequest(second.ServiceProvider, credential);
        await middleware.InvokeAsync(denied);
        transport.PermissionReads.Should().Be(2);
        denied.Response.StatusCode.Should().Be(expectedStatus);
        denied.User.Identity!.IsAuthenticated.Should().BeFalse();
    }

    [Fact]
    public async Task OneDayExpiryIsPersistedWithinTheIssuanceWindow()
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildProvider(tenantId);
        var before = DateTime.UtcNow;
        await CreateRestrictedKeyAsync(services, tenantId);
        var after = DateTime.UtcNow;

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var saved = await db.ApiKeys.AsNoTracking().SingleAsync();

        // The audit layer stamps CreatedAt on save, after the expiry calculation.
        saved.ExpiresAt.HasValue.Should().BeTrue();
        var expiry = saved.ExpiresAt.GetValueOrDefault();
        expiry.Kind.Should().Be(DateTimeKind.Utc);
        (expiry >= before.AddDays(1)).Should().BeTrue();
        (expiry <= after.AddDays(1)).Should().BeTrue();
    }

    [Fact]
    public async Task ExpiryAtLookupStopsBeforeCountersAndPermissions()
    {
        var tenantId = Guid.NewGuid();
        var clock = Substitute.For<TimeProvider>();
        await using var services = BuildProvider(tenantId, Guid.NewGuid(), s => s.AddSingleton(clock));
        var credential = await CreateRestrictedKeyAsync(services, tenantId);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var key = await db.ApiKeys.AsNoTracking().SingleAsync();
        clock.GetUtcNow().Returns(new DateTimeOffset(key.ExpiresAt!.Value));

        await VerifyDenialAsync(services, credential, StatusCodes.Status401Unauthorized, "192.0.2.1");
        var permissions = services.GetRequiredService<IUserPermissionCache>();
        await permissions.DidNotReceiveWithAnyArgs().GetPermissionsAsync(default);
    }

    [Theory]
    [InlineData("revoked", StatusCodes.Status401Unauthorized)]
    [InlineData("rotated", StatusCodes.Status401Unauthorized)]
    [InlineData("deleted", StatusCodes.Status401Unauthorized)]
    [InlineData("creator", StatusCodes.Status401Unauthorized)]
    [InlineData("tenant", StatusCodes.Status401Unauthorized)]
    [InlineData("expired", StatusCodes.Status401Unauthorized)]
    [InlineData("scopes", StatusCodes.Status403Forbidden)]
    [InlineData("address", StatusCodes.Status403Forbidden)]
    [InlineData("metadata", StatusCodes.Status200OK)]
    public async Task DispatchUsesGrantAfterPermissionLookup(string change, int expectedStatus)
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var localizer = Substitute.For<ILocalizer>();
        localizer["auth.forbidden"].Returns("localized-denial");
        var authorityResolver = Substitute.For<ICreatorSecurityAuthorityResolver>();
        await using var services = BuildProvider(
            tenantId,
            creatorId,
            s =>
            {
                s.AddSingleton(localizer);
                s.AddSingleton(authorityResolver);
            }
        );
        var credential = await CreateRestrictedKeyAsync(services, tenantId, "apikeys.view,webhooks.view");
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var permissions = provider.GetRequiredService<IUserPermissionCache>();
        authorityResolver
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                // Commit from a different request after the original row was read.
                var ct = call.Arg<CancellationToken>();
                await using var writer = services.CreateAsyncScope();
                var db = writer.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
                var key = await db.ApiKeys.SingleAsync(ct);
                switch (change)
                {
                    case "revoked":
                        key.RevokedAt = DateTime.UtcNow;
                        break;
                    case "rotated":
                        key.KeyHash = Guid.NewGuid().ToString("N");
                        break;
                    case "deleted":
                        key.IsDeleted = true;
                        break;
                    case "creator":
                        key.CreatedBy = Guid.NewGuid();
                        break;
                    case "tenant":
                        key.TenantId = Guid.NewGuid();
                        break;
                    case "expired":
                        key.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                        break;
                    case "scopes":
                        key.Scopes = "webhooks.view";
                        break;
                    case "address":
                        key.IpWhitelist = "192.0.2.2";
                        break;
                    case "metadata":
                        key.Name = "Renamed client";
                        key.LastUsedAt = DateTime.UtcNow;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(change));
                }
                await db.SaveChangesAsync(ct);
                return new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["KEY_READER"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    []
                );
            });

        var context = CreateRequest(provider, credential);
        using var body = new MemoryStream();
        context.Response.Body = body;
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));

        await authorityResolver
            .Received(1)
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>());
        if (expectedStatus == StatusCodes.Status200OK)
        {
            ReferenceEquals(reached, stop).Should().BeTrue();
            context.User.Identity!.IsAuthenticated.Should().BeTrue();
            return;
        }

        reached.Should().BeNull();
        permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        context.Items.ContainsKey(ApiKeyRequestItemKeys.EffectiveSecurityContext).Should().BeFalse();
        context.User.Identity!.IsAuthenticated.Should().BeFalse();
        context.Response.StatusCode.Should().Be(expectedStatus);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var response = await reader.ReadToEndAsync();
        response.Should().NotBeEmpty();
        if (expectedStatus == StatusCodes.Status403Forbidden)
            response.Contains("localized-denial", StringComparison.Ordinal).Should().BeTrue();
        response.Contains(credential.PlainTextKey, StringComparison.Ordinal).Should().BeFalse();
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public async Task ExpiryIsCheckedAfterPermissionResolution(int ticksFromExpiry, bool allowed)
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var clock = Substitute.For<TimeProvider>();
        var authorityResolver = Substitute.For<ICreatorSecurityAuthorityResolver>();
        await using var services = BuildProvider(
            tenantId,
            creatorId,
            s =>
            {
                s.AddSingleton(clock);
                s.AddSingleton(authorityResolver);
            }
        );
        var credential = await CreateRestrictedKeyAsync(services, tenantId);
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<IntegrationsDbContext>();
        var key = await db.ApiKeys.AsNoTracking().SingleAsync();
        var deadline = new DateTimeOffset(key.ExpiresAt!.Value);
        var now = deadline.AddSeconds(-1);
        clock.GetUtcNow().Returns(_ => now);
        var permissions = provider.GetRequiredService<IUserPermissionCache>();
        authorityResolver
            .ResolveForApiKeyAsync(tenantId, creatorId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                now = deadline.AddTicks(ticksFromExpiry);
                return new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["KEY_READER"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    []
                );
            });

        var context = CreateRequest(provider, credential);
        using var body = new MemoryStream();
        context.Response.Body = body;
        // Stop at dispatch, before the background usage writer starts.
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));

        now.Should().Be(deadline.AddTicks(ticksFromExpiry));
        if (allowed)
        {
            ReferenceEquals(reached, stop).Should().BeTrue();
            context.User.Identity!.IsAuthenticated.Should().BeTrue();
            return;
        }

        reached.Should().BeNull();
        permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        context.Items.ContainsKey(ApiKeyRequestItemKeys.EffectiveSecurityContext).Should().BeFalse();
        context.User.Identity!.IsAuthenticated.Should().BeFalse();
        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var response = await reader.ReadToEndAsync();
        response.Should().NotBeEmpty();
        response.Contains(credential.PlainTextKey, StringComparison.Ordinal).Should().BeFalse();
    }

    [Fact]
    public async Task ExpiredKeyStopsBeforePermissionLookupAfterPreviousDispatch()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var transport = new IdentityPermissionTransport(creatorId);
        using var client = new HttpClient(transport)
        {
            BaseAddress = new Uri("https://identity.invalid/"),
        };
        await using var services = BuildSplitHost(tenantId, creatorId, client);
        var credential = await CreateRestrictedKeyAsync(services, tenantId);
        var middleware = await VerifyInitialDispatchAsync(services, credential, transport);

        // Move the persisted deadline across the boundary without sleeping or changing grants.
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            var key = await db.ApiKeys.SingleAsync();
            key.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        await using var next = services.CreateAsyncScope();
        var denied = CreateRequest(next.ServiceProvider, credential);
        using var body = new MemoryStream();
        denied.Response.Body = body;
        await middleware.InvokeAsync(denied);

        denied.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        denied.User.Identity!.IsAuthenticated.Should().BeFalse();
        transport.PermissionReads.Should().Be(1);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var response = await reader.ReadToEndAsync();
        response.Should().NotBeEmpty();
        response.Contains(credential.PlainTextKey, StringComparison.Ordinal).Should().BeFalse();
    }

    [Fact]
    public async Task NarrowedKeyScopesTakeEffectWithoutChangingTheCreatorGrant()
    {
        const string before = "apikeys.view,webhooks.view";
        const string after = "webhooks.view";
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var editor = Guid.NewGuid().ToString();
        var transport = new IdentityPermissionTransport(creatorId)
        {
            Permissions = ["apikeys.view"],
        };
        using var client = new HttpClient(transport)
        {
            BaseAddress = new Uri("https://identity.invalid/"),
        };
        await using var services = BuildSplitHost(tenantId, creatorId, client);
        var credential = await CreateRestrictedKeyAsync(services, tenantId, before);
        var middleware = await VerifyInitialDispatchAsync(services, credential, transport);

        var change = new UpdateApiKeyCommand(
            credential.Id,
            tenantId,
            Name: null,
            Description: null,
            Scopes: after,
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: null,
            ChangedByUserId: editor,
            ChangedByUserName: "Scope editor"
        );
        // An identical second command must not create a second scope transition.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var scope = services.CreateAsyncScope();
            var update = ActivatorUtilities.CreateInstance<UpdateApiKeyCommandHandler>(
                scope.ServiceProvider
            );
            var result = await update.Handle(change, CancellationToken.None);
            result.IsSuccess.Should().BeTrue();
        }

        await using var next = services.CreateAsyncScope();
        var denied = CreateRequest(next.ServiceProvider, credential);
        using var body = new MemoryStream();
        denied.Response.Body = body;
        await middleware.InvokeAsync(denied);
        transport.PermissionReads.Should().Be(2);
        denied.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        denied.User.Identity!.IsAuthenticated.Should().BeFalse();
        body.Position = 0;
        using var reader = new StreamReader(body);
        var response = await reader.ReadToEndAsync();
        response.Should().NotBeEmpty();
        response.Contains(credential.PlainTextKey, StringComparison.Ordinal).Should().BeFalse();

        var db = next.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        var entry = await db.ApiKeyScopeChangeLogs.AsNoTracking().SingleAsync();
        entry.TenantId.Should().Be(tenantId);
        entry.ApiKeyId.Should().Be(Guid.Parse(credential.Id));
        entry.ChangedByUserId.Should().Be(editor);
        entry.ChangedByUserName.Should().Be("Scope editor");
        entry.PreviousScopes.Should().Be(before);
        entry.NewScopes.Should().Be(after);
    }

    private static ServiceProvider BuildCreatorHost(Guid tenantId, User creator)
    {
        var users = Substitute.For<IUserRepository>();
        users.GetWithRolesAsync(creator.Id, Arg.Any<CancellationToken>()).Returns(creator);
        var tenants = Substitute.For<ITenantRepository>();
        tenants.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var services = BuildProvider(
            tenantId,
            creator.Id,
            registrations =>
            {
                var permRepo = Substitute.For<IPermissionRepository>();
                permRepo.GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>()).Returns([]);
                registrations.AddSingleton(users);
                registrations.AddSingleton(tenants);
                registrations.AddSingleton(Substitute.For<ITenantMembershipContextResolver>());
                registrations.AddSingleton(permRepo);
                registrations.AddSingleton<IUserSecurityService, UserSecurityService>();
                registrations.AddScoped<ICreatorSecurityAuthorityResolver, CreatorSecurityAuthorityResolver>();
            }
        );
        var permissions = services.GetRequiredService<IUserPermissionCache>();
        permissions
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        return services;
    }

    private static async Task<DateTime> VerifyAuthorizedDispatchAsync(
        ServiceProvider services,
        CreateApiKeyResult credential,
        Guid tenantId
    )
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<IntegrationsDbContext>();
        var key = await db.ApiKeys.AsNoTracking().SingleAsync();
        key.Id.Should().Be(Guid.Parse(credential.Id));
        key.TenantId.Should().Be(tenantId);
        key.ExpiresAt.HasValue.Should().BeTrue();
        key.Scopes.Should().Be("apikeys.view,webhooks.view");

        var permissions = provider.GetRequiredService<IUserPermissionCache>();
        permissions.ClearReceivedCalls();
        var context = CreateRequest(provider, credential);
        // Stop at downstream entry before the background usage writer starts.
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));
        ReferenceEquals(reached, stop).Should().BeTrue();
        context.User.Identity!.IsAuthenticated.Should().BeTrue();
        context.User.FindFirst(ClaimTypes.NameIdentifier)!.Value.Should().Be(credential.Id);
        context.User.FindFirst("tenantId")!.Value.Should().Be(tenantId.ToString());
        context.User.FindFirst("auth_method")!.Value.Should().Be("api_key");
        permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        context.Items
            .TryGetValue(ApiKeyRequestItemKeys.EffectiveSecurityContext, out var stored)
            .Should()
            .BeTrue();
        var effective = Assert.IsType<ApiKeyEffectiveSecurityContext>(stored);
        effective.ApiKeyId.Should().Be(key.Id);
        effective.TenantId.Should().Be(tenantId);
        effective.Permissions.Count.Should().Be(1);
        effective.Permissions.Contains("apikeys.view").Should().BeTrue();
        return key.ExpiresAt.GetValueOrDefault();
    }

    private static ServiceProvider BuildSplitHost(
        Guid tenantId,
        Guid creatorId,
        HttpClient client,
        IApiKeyCounterStore? counterStore = null
    ) =>
        BuildProvider(
            tenantId,
            creatorId,
            registrations =>
            {
                registrations.AddTransient<IUserPermissionCache>(_ => new HttpUserPermissionCache(
                    client
                ));
                registrations.AddTransient<ICreatorSecurityAuthorityResolver>(_ =>
                    new HttpCreatorSecurityAuthorityResolver(client)
                );
                if (counterStore is not null)
                {
                    registrations.AddSingleton(counterStore);
                }
            }
        );

    private static async Task<ApiKeyUsageMiddleware> VerifyInitialDispatchAsync(
        ServiceProvider services,
        CreateApiKeyResult credential,
        IdentityPermissionTransport transport
    )
    {
        // Stop at downstream entry so no background usage writer is scheduled.
        var stop = new OperationCanceledException();
        var middleware = new ApiKeyUsageMiddleware(_ => Task.FromException(stop), services);
        await using (var first = services.CreateAsyncScope())
        {
            var context = CreateRequest(first.ServiceProvider, credential);
            var reached = await Record.ExceptionAsync(() => middleware.InvokeAsync(context));
            ReferenceEquals(reached, stop).Should().BeTrue();
            context.User.Identity!.IsAuthenticated.Should().BeTrue();
            context.User.FindFirst("auth_method")!.Value.Should().Be("api_key");
            transport.PermissionReads.Should().Be(1);
        }

        return middleware;
    }

    private sealed class IdentityPermissionTransport(Guid creatorId) : HttpMessageHandler
    {
        public string[] Permissions { get; set; } = ["apikeys.view", "webhooks.view"];
        public int PermissionReads { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            const string root = "/api/v1/Permissions/internal";
            var path = request.RequestUri!.AbsolutePath;
            object payload;
            if (
                path.StartsWith($"{root}/tenant/", StringComparison.Ordinal)
                && path.EndsWith($"/creator/{creatorId:D}/api-key-authority", StringComparison.Ordinal)
            )
            {
                PermissionReads++;
                payload = new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    [],
                    Permissions,
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    []
                );
            }
            else
                throw new InvalidOperationException($"Unexpected Identity permission request: {path}");

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(payload) }
            );
        }
    }

    private static DefaultHttpContext CreateRequest(
        IServiceProvider provider,
        CreateApiKeyResult credential
    )
    {
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Headers["X-API-Key"] = credential.PlainTextKey;
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.1");
        return context;
    }

    private static User CreateKeyReader(Guid tenantId)
    {
        var permission = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "apikeys",
            Action = "view",
        };
        var tenant = new Tenant { Id = tenantId };
        tenant.TenantPermissions.Add(
            new TenantPermission
            {
                TenantId = tenantId,
                PermissionId = permission.Id,
                Permission = permission,
            }
        );
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Code = "KEY_READER",
            TenantId = tenantId,
        };
        role.RolePermissions.Add(
            new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id,
                Permission = permission,
            }
        );
        var creator = new User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Tenant = tenant,
        };
        creator.UserRoles.Add(
            new UserRole
            {
                UserId = creator.Id,
                RoleId = role.Id,
                Role = role,
                TenantId = tenantId,
            }
        );
        return creator;
    }

    private static async Task<CreateApiKeyResult> CreateRestrictedKeyAsync(
        ServiceProvider services,
        Guid tenantId,
        string scopes = "apikeys.view",
        string ipWhitelist = "192.0.2.1"
    )
    {
        await using var scope = services.CreateAsyncScope();
        var create = ActivatorUtilities.CreateInstance<CreateApiKeyCommandHandler>(
            scope.ServiceProvider
        );
        var result = await create.Handle(
            new CreateApiKeyCommand(
                tenantId,
                "Restricted client",
                scopes,
                ExpiryDays: 1,
                IpWhitelist: ipWhitelist
            ),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private static async Task VerifyDenialAsync(
        ServiceProvider services,
        CreateApiKeyResult credential,
        int expectedStatus,
        string remote = "192.0.2.2"
    )
    {
        await using var scope = services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers["X-API-Key"] = credential.PlainTextKey;
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        cache.ClearReceivedCalls();
        var permissions = scope.ServiceProvider.GetRequiredService<IUserPermissionCache>();
        permissions.ClearReceivedCalls();
        using var body = new MemoryStream();
        context.Response.Body = body;
        var middleware = new ApiKeyUsageMiddleware(
            _ =>
            {
                throw new InvalidOperationException("A denied key reached dispatch.");
            },
            services
        );

        await middleware.InvokeAsync(context);

        // Other denial paths run after rate limiting and can return the same status.
        cache.ReceivedCalls().Should().BeEmpty();
        permissions.DidNotReceiveWithAnyArgs().PrimeCache(default, default!, default!);
        context.Items.ContainsKey(ApiKeyRequestItemKeys.EffectiveSecurityContext).Should().BeFalse();
        context.User.Identity!.IsAuthenticated.Should().BeFalse();
        context.Response.StatusCode.Should().Be(expectedStatus);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var response = await reader.ReadToEndAsync();
        response.Should().NotBeEmpty();
        response.Contains(credential.PlainTextKey, StringComparison.Ordinal).Should().BeFalse();
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    public async Task ConcurrentIssuersRecountAfterAnInFlightWrite(int existing, int expected)
    {
        var tenantId = Guid.NewGuid();
        await using var services = BuildProvider(tenantId);
        var features = services.GetRequiredService<IFeatureChecker>();
        features.GetLimitAsync(tenantId, "Integrations.ApiKeys.MaxPerTenant", default).Returns(5);
        var tokens = services.GetRequiredService<IActivePersonalTokenCountReader>();
        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        tokens.CountActiveAsync(tenantId, Arg.Any<DateTime>(), default).Returns(_ =>
        {
            if (Interlocked.Increment(ref calls) != 1)
                return Task.FromResult(existing);
            counted.SetResult();
            return resume.Task;
        });

        async Task<Result<CreateApiKeyResult>> IssueAsync(string name)
        {
            await using var scope = services.CreateAsyncScope();
            var handler = ActivatorUtilities.CreateInstance<CreateApiKeyCommandHandler>(
                scope.ServiceProvider
            );
            return await handler.Handle(new CreateApiKeyCommand(tenantId, name, "apikeys.view", 1), default);
        }

        var first = IssueAsync("First");
        await counted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = IssueAsync("Second");
        resume.SetResult(existing);
        var results = await Task.WhenAll(first, second);

        Assert.Equal(expected, results.Count(r => r.IsSuccess));
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Equal("ApiKey.QuotaExceeded", r.Error.Code));
        await using var verify = services.CreateAsyncScope();
        var db = verify.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        Assert.Equal(5, existing + await db.ApiKeys.CountAsync(k => k.TenantId == tenantId));
    }

    private static ServiceProvider BuildProvider(
        Guid tenantId,
        Guid? creatorId = null,
        Action<IServiceCollection>? configure = null
    )
    {
        var actor = Substitute.For<ICurrentUser>();
        actor.Id.Returns(creatorId ?? Guid.NewGuid());
        actor.TenantId.Returns(tenantId);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        ids.TryDecrypt(Arg.Any<string>()).Returns(call => Guid.Parse(call.Arg<string>()));
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Integrations.ApiKeys.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var options = new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIntegrationsModule(new ConfigurationBuilder().Build());
        services.AddScoped<IntegrationsDbContext>(_ => new SqlServerIntegrationsDbContext(
            options,
            new DatabaseOptions(),
            actor
        ));
        services.AddSingleton(ids);
        services.AddSingleton(features);
        services.AddSingleton(actor);
        services.AddSingleton<IDistributedLock, InMemoryDistributedLock>();
        services.AddScoped<TenantCredentialUsage>();
        services.AddSingleton(Substitute.For<IActivePersonalTokenCountReader>());
        services.AddSingleton(Substitute.For<ICacheService>());
        services.AddSingleton(Substitute.For<IUserPermissionCache>());
        var defaultAuthority = Substitute.For<ICreatorSecurityAuthorityResolver>();
        defaultAuthority
            .ResolveForApiKeyAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new CreatorAuthorityResult(
                    CreatorAuthorityStatus.Authorized,
                    ["KEY_READER"],
                    ["apikeys.view"],
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    []
                )
            );
        services.AddSingleton(defaultAuthority);
        services.AddSingleton<IApiKeyCounterStore>(sp =>
            new InMemoryApiKeyCounterStore(sp.GetService<TimeProvider>())
        );
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
