using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Caching;

/// <summary>
/// Deterministic TOCTOU interleaving and cache-outage resilience tests for custom-domain origin
/// validation, RoleGraph tenant entitlements, tenant-permission cascade retries, and node-level
/// security-policy caching.
/// </summary>
public sealed class CacheFenceConcurrencyAndResilienceTests : IDisposable
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());
    private readonly MemoryCacheService _cacheService;

    public CacheFenceConcurrencyAndResilienceTests()
    {
        _cacheService = new MemoryCacheService(
            _memoryCache,
            NullLogger<MemoryCacheService>.Instance
        );
    }

    public void Dispose() => _memoryCache.Dispose();

    [Fact]
    public async Task AuthOriginAndVerifiedOrigin_InFlightMissDuringDomainRemoval_NeverRestoresRemovedDomainAndPreservesUnrelatedHits()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var removedDomainId = Guid.NewGuid();

        var removedTenant = new Tenant
        {
            Id = tenantId,
            Name = "Removed Domain Club",
            Code = "REMCLUB",
            IsActive = true,
        };
        var removedDomain = new TenantDomain
        {
            Id = removedDomainId,
            TenantId = tenantId,
            Domain = "removed-race.club.org",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = removedTenant,
        };
        var healthyOtherDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            Domain = "healthy-other.club.org",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = otherTenantId,
                Name = "Other Healthy Club",
                Code = "OTHERCLUB",
                IsActive = true,
            },
        };

        var inFlightLookupStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseInFlightLookup = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var lookupAttempt = 0;

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("healthy-other.club.org", Arg.Any<CancellationToken>())
            .Returns(healthyOtherDomain);
        domainRepo
            .GetActiveVerifiedByDomainAsync("removed-race.club.org", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var attempt = Interlocked.Increment(ref lookupAttempt);
                if (attempt == 1)
                {
                    inFlightLookupStarted.TrySetResult();
                    return WaitAndReturnAsync(releaseInFlightLookup.Task, removedDomain);
                }

                // Subsequent reads after domain removal commit return null.
                return Task.FromResult<TenantDomain?>(null);
            });
        domainRepo
            .GetByIdAsync(removedDomainId, ct: Arg.Any<CancellationToken>())
            .Returns(removedDomain);

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Production);

        var evaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" }),
            hostEnvironment: hostEnv,
            cache: _cacheService
        );
        var originVerifier = new VerifiedOriginEvaluator(
            domainRepo,
            _cacheService,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    EnableDynamicVerifiedDomainCorsAndCsrf = true,
                }
            ),
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" }),
            hostEnv
        );

        // Warm unrelated tenant's custom domain cache so we prove per-host eviction preserves hits.
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://healthy-other.club.org",
                otherTenantId,
                "OTHERCLUB",
                isAdmin: true
            )
        )
            .Should()
            .BeNull();

        // Start in-flight lookup for removed-race.club.org before domain removal and hold it on SQL.
        var inFlightRefreshCheck = evaluator.ValidateRefreshOriginAsync(
            "https://removed-race.club.org",
            tenantId,
            "REMCLUB",
            isAdmin: true
        );
        await inFlightLookupStarted.Task;

        // While lookup 1 is paused holding the healthy snapshot, RemoveTenantDomain commits & evicts.
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("enc-rem-tenant").Returns(tenantId);
        ids.TryDecrypt("enc-rem-domain").Returns(removedDomainId);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var removeHandler = new RemoveTenantDomainCommandHandler(
            domainRepo,
            uow,
            ids,
            localizer,
            verifiedOriginEvaluator: originVerifier
        );
        var removeResult = await removeHandler.Handle(
            new RemoveTenantDomainCommand("enc-rem-tenant", "enc-rem-domain"),
            CancellationToken.None
        );
        removeResult.IsSuccess.Should().BeTrue();

        // Release stale lookup 1 so it reaches its post-read cache publish step AFTER eviction completed.
        releaseInFlightLookup.TrySetResult();
        _ = await inFlightRefreshCheck;

        // Any subsequent refresh or CORS/CSRF origin check MUST reject immediately (never cached for 60s).
        var afterRemovalAuth = await evaluator.ValidateRefreshOriginAsync(
            "https://removed-race.club.org",
            tenantId,
            "REMCLUB",
            isAdmin: true
        );
        afterRemovalAuth.Should().NotBeNull();
        afterRemovalAuth!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        (await originVerifier.IsVerifiedOriginAsync("https://removed-race.club.org"))
            .Should()
            .BeFalse();

        // Unrelated healthy domain remained cached (still 1 repository hit total).
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://healthy-other.club.org",
                otherTenantId,
                "OTHERCLUB",
                isAdmin: true
            )
        )
            .Should()
            .BeNull();
        await domainRepo
            .Received(1)
            .GetActiveVerifiedByDomainAsync("healthy-other.club.org", Arg.Any<CancellationToken>());
    }

    private static async Task<TenantDomain?> WaitAndReturnAsync(Task gate, TenantDomain? result)
    {
        await gate;
        return result;
    }
}
