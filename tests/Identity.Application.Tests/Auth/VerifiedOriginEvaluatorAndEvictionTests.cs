using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Events;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Events;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Tests verifying bounded TTL caching and immediate cache eviction of verified custom-domain
/// origin trust decisions across <see cref="VerifiedOriginEvaluator"/> and all tenant/domain
/// status mutation handlers (<c>GAP-02</c>).
/// </summary>
public sealed class VerifiedOriginEvaluatorAndEvictionTests
{
    private static VerifiedOriginEvaluator CreateEvaluator(
        ITenantDomainRepository domainRepo,
        CentralFederationOptions? federation = null
    )
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        var cache = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );

        return new VerifiedOriginEvaluator(
            domainRepo,
            cache,
            MsOptions.Create(
                federation
                    ?? new CentralFederationOptions
                    {
                        Enabled = true,
                        EnableDynamicVerifiedDomainCorsAndCsrf = true,
                    }
            ),
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" }),
            env
        );
    }

    [Fact]
    public async Task Evaluator_CachesDecisions_AndReflectsRevocationImmediatelyAfterEviction()
    {
        var tenantId = Guid.NewGuid();
        var activeRecord = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = "portal.club.com",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = tenantId,
                Name = "Club",
                Code = "club",
                IsActive = true,
                IsDeleted = false,
                IsSuspended = false,
            },
        };

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.club.com", Arg.Any<CancellationToken>())
            .Returns(activeRecord);
        domainRepo
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([activeRecord]);

        var evaluator = CreateEvaluator(domainRepo);

        // First call queries repository and caches true
        (await evaluator.IsVerifiedOriginAsync("https://portal.club.com")).Should().BeTrue();
        (await evaluator.IsVerifiedOriginAsync("https://portal.club.com")).Should().BeTrue();
        await domainRepo
            .Received(1)
            .GetActiveVerifiedByDomainAsync("portal.club.com", Arg.Any<CancellationToken>());

        // Simulate tenant suspension: repo now returns null; cache holds true until evicted
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.club.com", Arg.Any<CancellationToken>())
            .Returns((TenantDomain?)null);
        (await evaluator.IsVerifiedOriginAsync("https://portal.club.com")).Should().BeTrue();

        await evaluator.EvictTenantDomainsAsync(tenantId);
        (await evaluator.IsVerifiedOriginAsync("https://portal.club.com")).Should().BeFalse();

        // Simulate restoration + global EvictAllAsync
        domainRepo
            .GetActiveVerifiedByDomainAsync("portal.club.com", Arg.Any<CancellationToken>())
            .Returns(activeRecord);
        await evaluator.EvictAllAsync();
        (await evaluator.IsVerifiedOriginAsync("https://portal.club.com")).Should().BeTrue();
    }

    [Fact]
    public async Task DomainAndSubscriptionHandlers_InvokeVerifiedOriginEvictionOnMutations()
    {
        var tenantId = Guid.NewGuid();
        var domainId = Guid.NewGuid();
        var domainEntity = new TenantDomain
        {
            Id = domainId,
            TenantId = tenantId,
            Domain = "fans.club.org",
            Type = "custom",
            IsVerified = false,
            IsActive = true,
            VerificationToken = "tok-123",
        };

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo.GetByIdAsync(domainId, ct: Arg.Any<CancellationToken>()).Returns(domainEntity);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-t").Returns(tenantId);
        idEnc.TryDecrypt("enc-d").Returns(domainId);
        idEnc.Encrypt(domainId).Returns("enc-d");
        var dns = Substitute.For<IDnsVerificationService>();
        dns.VerifyDomainAsync(
                "fans.club.org",
                "tok-123",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(true, true, true, "ok", null));
        var localizer = Substitute.For<ILocalizer>();
        var evaluator = Substitute.For<IVerifiedOriginEvaluator>();

        var verifyHandler = new VerifyTenantDomainCommandHandler(
            domainRepo,
            uow,
            idEnc,
            dns,
            localizer,
            MsOptions.Create(new TenancySettings()),
            verifiedOriginEvaluator: evaluator
        );
        var verifyResult = await verifyHandler.Handle(
            new VerifyTenantDomainCommand("enc-t", "enc-d"),
            CancellationToken.None
        );
        verifyResult.IsSuccess.Should().BeTrue();
        await evaluator.Received(1).EvictDomainAsync("fans.club.org", Arg.Any<CancellationToken>());

        var removeHandler = new RemoveTenantDomainCommandHandler(
            domainRepo,
            uow,
            idEnc,
            localizer,
            verifiedOriginEvaluator: evaluator
        );
        var removeResult = await removeHandler.Handle(
            new RemoveTenantDomainCommand("enc-t", "enc-d"),
            CancellationToken.None
        );
        removeResult.IsSuccess.Should().BeTrue();
        await evaluator.Received(2).EvictDomainAsync("fans.club.org", Arg.Any<CancellationToken>());

        // Verify SubscriptionSuspendedEventHandler evicts tenant + descendant custom domains
        var childId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Club",
                    Code = "club",
                }
            );
        tenantRepo
            .GetByIdAsync(childId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = childId,
                    Name = "Child",
                    Code = "child",
                }
            );
        tenantRepo.GetDescendantIdsAsync(tenantId, Arg.Any<CancellationToken>()).Returns([childId]);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetPagedAsync(
                page: 1,
                pageSize: int.MaxValue,
                isActive: true,
                accessibleTenantIds: Arg.Any<Guid[]>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<global::Identity.Domain.Entities.User>(), 0));

        var suspendHandler = new SubscriptionSuspendedEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionSuspendedEventHandler>.Instance,
            evaluator
        );
        await suspendHandler.Handle(
            new Core.Application.Events.DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(tenantId, "Overdue")
            ),
            CancellationToken.None
        );
        await evaluator.Received(1).EvictTenantDomainsAsync(tenantId, Arg.Any<CancellationToken>());
        await evaluator.Received(1).EvictTenantDomainsAsync(childId, Arg.Any<CancellationToken>());
    }
}
