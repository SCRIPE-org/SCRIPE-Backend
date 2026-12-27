using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetCohortAnalysis;
using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Entitlements.Application.Queries.Analytics.GetTenantHealthScores;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;
using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace Entitlements.Application.Tests;

/// <summary>
/// Regression suite verifying that internal tenants (<c>SCRIPE</c>) and internal editions
/// (<c>scripe-internal</c>, <see cref="EditionScope.Internal"/>) are blocked from Stripe Connect
/// onboarding/updates and excluded from all commercial KPIs, billing dashboards, LTV, exports,
/// analytics snapshots, tenant health scores, edition rollouts, and free-edition counts.
/// </summary>
public sealed class InternalEditionAndAnalyticsExclusionTests
{
    private static readonly Guid TestScripeTenantId = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static PostgreSqlEntitlementsDbContext CreateDb(
        DbContextOptions<PostgreSqlEntitlementsDbContext> options,
        Guid? tenantId = null
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        if (tenantId.HasValue)
        {
            currentUser.TenantId.Returns(tenantId.Value);
            currentUser.EffectiveTenantId.Returns(tenantId.Value);
        }

        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
    }

    private static ITenantInfoResolver ResolverWithScripeInternal(Guid? customerTenantId = null)
    {
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { TestScripeTenantId });

        resolver
            .GetByIdAsync(TestScripeTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    TestScripeTenantId,
                    "SCRIPE",
                    "SCRIPE",
                    IsInternal: true,
                    CountryCode: "EG"
                )
            );

        if (customerTenantId.HasValue)
        {
            var customerInfo = new TenantBasicInfo(
                customerTenantId.Value,
                "Al Ahly SC",
                "ALAHLY",
                IsInternal: false,
                CountryCode: "EG"
            );
            resolver
                .GetByIdAsync(customerTenantId.Value, Arg.Any<CancellationToken>())
                .Returns(customerInfo);
            resolver
                .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
                .Returns(
                    new Dictionary<Guid, TenantBasicInfo>
                    {
                        [customerTenantId.Value] = customerInfo,
                    }
                );
        }
        else
        {
            resolver
                .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
                .Returns(new Dictionary<Guid, TenantBasicInfo>());
        }

        return resolver;
    }

    // ── 1. Stripe Connect Guards ───────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateConnectAccount_RejectsMissingOrInternalTenant_WithoutCallingStripe(
        bool tenantExistsAsInternal
    )
    {
        var tenantId = tenantExistsAsInternal ? TestScripeTenantId : Guid.NewGuid();

        var accountRepo = Substitute.For<ITenantStripeAccountRepository>();
        var connectService = Substitute.For<IStripeConnectService>();
        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                tenantExistsAsInternal
                    ? new TenantBasicInfo(tenantId, "SCRIPE", "SCRIPE", IsInternal: true)
                    : null
            );

        var handler = new CreateConnectAccountCommandHandler(
            accountRepo,
            connectService,
            _enc,
            uow,
            CreateLocalizer(),
            resolver,
            NullLogger<CreateConnectAccountCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new CreateConnectAccountCommand(_enc.Encrypt(tenantId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await connectService
            .DidNotReceiveWithAnyArgs()
            .CreateExpressAccountAsync(default, default, default);
        await accountRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefreshOnboardingLink_RejectsMissingOrInternalTenant_WithoutCallingStripe(
        bool tenantExistsAsInternal
    )
    {
        var tenantId = tenantExistsAsInternal ? TestScripeTenantId : Guid.NewGuid();

        var accountRepo = Substitute.For<ITenantStripeAccountRepository>();
        accountRepo
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantStripeAccount
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StripeAccountId = "acct_stale",
                }
            );

        var connectService = Substitute.For<IStripeConnectService>();
        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                tenantExistsAsInternal
                    ? new TenantBasicInfo(tenantId, "SCRIPE", "SCRIPE", IsInternal: true)
                    : null
            );

        var handler = new RefreshOnboardingLinkCommandHandler(
            accountRepo,
            connectService,
            _enc,
            uow,
            CreateLocalizer(),
            resolver,
            NullLogger<RefreshOnboardingLinkCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new RefreshOnboardingLinkCommand(_enc.Encrypt(tenantId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await connectService.DidNotReceiveWithAnyArgs().RetrieveAccountAsync(default!, default);
        await connectService
            .DidNotReceiveWithAnyArgs()
            .CreateOnboardingLinkAsync(default!, default);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateTenantCommissionRate_RejectsMissingOrInternalTenant_WithoutSaving(
        bool tenantExistsAsInternal
    )
    {
        var tenantId = tenantExistsAsInternal ? TestScripeTenantId : Guid.NewGuid();

        var accountRepo = Substitute.For<ITenantStripeAccountRepository>();
        var existing = new TenantStripeAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StripeAccountId = "acct_stale",
            CommissionRate = 0.10m,
        };
        accountRepo.GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(existing);
        accountRepo.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);

        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                tenantExistsAsInternal
                    ? new TenantBasicInfo(tenantId, "SCRIPE", "SCRIPE", IsInternal: true)
                    : null
            );

        var handler = new UpdateTenantCommissionRateCommandHandler(
            accountRepo,
            _enc,
            uow,
            CreateLocalizer(),
            resolver,
            NullLogger<UpdateTenantCommissionRateCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new UpdateTenantCommissionRateCommand(_enc.Encrypt(tenantId), 0.25m),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        existing.CommissionRate.Should().Be(0.10m);
        accountRepo.DidNotReceiveWithAnyArgs().Update(default!);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task SyncCurrentTenantConnectAccount_AndGetDashboardLink_RejectInternalTenant()
    {
        var tenantId = TestScripeTenantId;
        var accountRepo = Substitute.For<ITenantStripeAccountRepository>();
        accountRepo
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantStripeAccount
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StripeAccountId = "acct_stale",
                    ChargesEnabled = true,
                    PayoutsEnabled = true,
                    OnboardingStatus = ConnectOnboardingStatus.Complete,
                }
            );
        var connectService = Substitute.For<IStripeConnectService>();
        var resolver = ResolverWithScripeInternal();

        var syncHandler = new SyncCurrentTenantConnectAccountCommandHandler(
            accountRepo,
            connectService,
            Substitute.For<IEditionRepository>(),
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IConnectPlatformSettingsRepository>(),
            _enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            CreateLocalizer(),
            resolver,
            NullLogger<SyncCurrentTenantConnectAccountCommandHandler>.Instance
        );

        var syncResult = await syncHandler.Handle(
            new SyncCurrentTenantConnectAccountCommand(_enc.Encrypt(tenantId)),
            CancellationToken.None
        );
        syncResult.IsFailure.Should().BeTrue();
        await connectService.DidNotReceiveWithAnyArgs().RetrieveAccountAsync(default!, default);

        var dashHandler = new GetConnectDashboardLinkQueryHandler(
            accountRepo,
            connectService,
            _enc,
            CreateLocalizer(),
            resolver
        );
        var dashResult = await dashHandler.Handle(
            new GetConnectDashboardLinkQuery(_enc.Encrypt(tenantId)),
            CancellationToken.None
        );
        dashResult.IsFailure.Should().BeTrue();
        await connectService
            .DidNotReceiveWithAnyArgs()
            .CreateDashboardLoginLinkAsync(default!, default);
    }

    // ── 2. SubscriptionRepository Commercial KPI Exclusions (Relational SQLite) ──

    [Fact]
    public async Task SubscriptionRepository_CommercialKpisAndListings_ExcludeInternalTenantAndEdition_WhileKeepingRuntimeLookup()
    {
        var connStr = $"Data Source=file:sub-kpi-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var commercialEditionId = Guid.NewGuid();
        var internalEditionId = Guid.NewGuid();
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        var customerC = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            await setupDb.Editions.AddRangeAsync(
                new Edition
                {
                    Id = commercialEditionId,
                    Name = "sports-pro",
                    DisplayNameEn = "Sports Pro",
                    Scope = EditionScope.Commercial,
                    AllowMonthly = true,
                    AllowYearly = true,
                },
                new Edition
                {
                    Id = internalEditionId,
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    DisplayNameEn = "SCRIPE Internal",
                    Scope = EditionScope.Internal,
                    IsSystem = true,
                }
            );

            await setupDb.TenantSubscriptions.AddRangeAsync(
                // Customer A: Active Monthly $100
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerA,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = now.AddDays(-10),
                    TotalAmount = 100m,
                    TotalAmountUsd = 100m,
                    Currency = Currency.USD,
                },
                // Customer B: Trialing
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerB,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Trial,
                    Status = SubscriptionStatus.Trialing,
                    IsActive = true,
                    StartDate = now.AddDays(-5),
                    TotalAmount = 0m,
                    TotalAmountUsd = 0m,
                    Currency = Currency.USD,
                },
                // Customer C: Canceled in last 30 days
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerC,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Yearly,
                    Status = SubscriptionStatus.Canceled,
                    IsActive = false,
                    StartDate = now.AddDays(-40),
                    ModifiedAt = now.AddDays(-2),
                    TotalAmount = 1200m,
                    TotalAmountUsd = 1200m,
                    Currency = Currency.USD,
                },
                // SCRIPE Internal Lifetime $0
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    EditionId = internalEditionId,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = now.AddDays(-20),
                    TotalAmount = 0m,
                    TotalAmountUsd = 0m,
                    Currency = Currency.EGP,
                },
                // Hypothetical commercial AddOn assigned to SCRIPE — must ALSO be excluded by internalTenantIds!
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = now.AddDays(-1),
                    TotalAmount = 999m,
                    TotalAmountUsd = 999m,
                    Currency = Currency.USD,
                }
            );

            await setupDb.SaveChangesAsync();
        }

        await using var db = CreateDb(options);
        var resolver = ResolverWithScripeInternal(customerA);
        var repo = new SubscriptionRepository(db, resolver);

        (await repo.CountActiveAsync(null, CancellationToken.None)).Should().Be(1);
        (await repo.CountActiveAsync(TestScripeTenantId, CancellationToken.None)).Should().Be(0);
        (await repo.CountTrialingAsync(null, CancellationToken.None)).Should().Be(1);
        (await repo.CountCancelledSinceAsync(now.AddDays(-30), null, CancellationToken.None))
            .Should()
            .Be(1);
        (await repo.ComputeMrrAsync(null, CancellationToken.None)).Should().Be(100m);
        (await repo.ComputeMrrAsync(TestScripeTenantId, CancellationToken.None)).Should().Be(0m);

        var breakdown = await repo.GetEditionBreakdownAsync(CancellationToken.None);
        breakdown.Should().ContainSingle();
        breakdown[0].EditionId.Should().Be(commercialEditionId);
        breakdown[0].Count.Should().Be(1);
        breakdown[0].Revenue.Should().Be(100m);

        var monthlyCounts = await repo.GetMonthlyNewSubscriptionCountsAsync(
            12,
            CancellationToken.None
        );
        monthlyCounts.Sum(m => m.Count).Should().Be(3);

        var allActive = await repo.GetAllActiveAsync(CancellationToken.None);
        allActive.Should().HaveCount(2);
        allActive.Select(s => s.TenantId).Should().NotContain(TestScripeTenantId);

        var allSubs = await repo.GetAllSubscriptionsAsync(CancellationToken.None);
        allSubs.Should().HaveCount(3);
        allSubs.Select(s => s.TenantId).Should().NotContain(TestScripeTenantId);

        // Runtime lookup for SCRIPE itself must still resolve its Lifetime internal subscription
        var scripeBase = await repo.GetActiveBaseAsync(TestScripeTenantId, CancellationToken.None);
        scripeBase.Should().NotBeNull();
        scripeBase!.EditionId.Should().Be(internalEditionId);
    }

    // ── 3. Billing Dashboard (including Invoices), Subscription Dashboard, LTV & Export ──

    [Fact]
    public async Task BillingDashboard_ExcludesInternalTenantInvoices_AndInternalEditionBreakdown()
    {
        var customerId = Guid.NewGuid();
        var commercialEditionId = Guid.NewGuid();
        var internalEditionId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.CountActiveAsync(null, Arg.Any<CancellationToken>()).Returns(1);
        subRepo.CountTrialingAsync(null, Arg.Any<CancellationToken>()).Returns(0);
        subRepo
            .CountCancelledSinceAsync(Arg.Any<DateTime>(), null, Arg.Any<CancellationToken>())
            .Returns(0);
        subRepo.ComputeMrrAsync(null, Arg.Any<CancellationToken>()).Returns(100m);
        subRepo
            .GetMonthlyNewSubscriptionCountsAsync(12, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<(DateTime Month, int Count)>());
        subRepo
            .GetEditionBreakdownAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<(Guid EditionId, int Count, decimal Revenue)>
                {
                    (commercialEditionId, 1, 100m),
                    (internalEditionId, 1, 0m),
                }
            );

        var invoiceRepo = Substitute.For<IInvoiceRepository>();
        invoiceRepo
            .GetPagedByTenantAsync(null, "Paid", 1, int.MaxValue, Arg.Any<CancellationToken>())
            .Returns(
                (
                    new List<Invoice>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = customerId,
                            Status = InvoiceStatus.Paid,
                            Total = 500m,
                            PaidAt = now,
                        },
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = TestScripeTenantId,
                            Status = InvoiceStatus.Paid,
                            Total = 9000m,
                            PaidAt = now,
                        },
                    },
                    2
                )
            );

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(commercialEditionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = commercialEditionId,
                    Name = "sports-pro",
                    DisplayNameEn = "Sports Pro",
                    Scope = EditionScope.Commercial,
                }
            );
        editionRepo
            .GetByIdAsync(internalEditionId, Arg.Any<CancellationToken>())
            .Returns(
                new Edition
                {
                    Id = internalEditionId,
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    DisplayNameEn = "SCRIPE Internal",
                    Scope = EditionScope.Internal,
                }
            );

        var handler = new GetBillingDashboardQueryHandler(
            subRepo,
            invoiceRepo,
            editionRepo,
            _enc,
            ResolverWithScripeInternal(customerId)
        );

        var result = await handler.Handle(
            new GetBillingDashboardQuery("USD"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalRevenue.Should().Be(500m);
        result.Value.RevenueTrend.Sum(p => p.Revenue).Should().Be(500m);
        result.Value.EditionBreakdown.Should().ContainSingle(b => b.EditionName == "Sports Pro");
    }

    [Fact]
    public async Task SubscriptionDashboard_AndProvider_ExcludeInternalTenantAndEditionOnPlatformView()
    {
        var customerId = Guid.NewGuid();
        var commercialEdition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "sports-pro",
            Scope = EditionScope.Commercial,
        };
        var internalEdition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = InternalTenantConstants.ScripeInternalEditionName,
            Scope = EditionScope.Internal,
        };

        var activeSubs = new List<TenantSubscription>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = customerId,
                EditionId = commercialEdition.Id,
                Edition = commercialEdition,
                Status = SubscriptionStatus.Active,
                Type = SubscriptionType.Monthly,
                TotalAmount = 149m,
                TotalAmountUsd = 149m,
                Currency = Currency.USD,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = TestScripeTenantId,
                EditionId = internalEdition.Id,
                Edition = internalEdition,
                Status = SubscriptionStatus.Active,
                Type = SubscriptionType.Lifetime,
                TotalAmount = 0m,
                TotalAmountUsd = 0m,
                Currency = Currency.EGP,
            },
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns(activeSubs);

        var resolver = ResolverWithScripeInternal(customerId);
        var caller = FakeCurrentUser.SystemProtectedUser().WithId(Guid.NewGuid());
        var dataScope = Substitute.For<IDataScopeService>();

        var dashHandler = new GetSubscriptionDashboardQueryHandler(
            subRepo,
            caller,
            dataScope,
            resolver
        );
        var dashResult = await dashHandler.Handle(
            new GetSubscriptionDashboardQuery(),
            CancellationToken.None
        );
        dashResult.IsSuccess.Should().BeTrue();
        dashResult.Value.TotalActiveSubscriptions.Should().Be(1);
        dashResult.Value.TotalMrrUsd.Should().Be(149m);
        dashResult
            .Value.RevenueByEdition.Select(e => e.EditionName)
            .Should()
            .NotContain(InternalTenantConstants.ScripeInternalEditionName);

        var provider = new SubscriptionDashboardProviderImpl(subRepo, caller, resolver);
        var kpis = await provider.GetKpisAsync(null, CancellationToken.None);
        kpis.TotalActiveSubscriptions.Should().Be(1);
        kpis.TotalMrrUsd.Should().Be(149m);
    }

    [Fact]
    public async Task LtvByEdition_AndExportSubscriptions_ExcludeInternalTenantAndEdition()
    {
        var customerId = Guid.NewGuid();
        var commercialEdition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "sports-pro",
            Scope = EditionScope.Commercial,
        };
        var internalEdition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = InternalTenantConstants.ScripeInternalEditionName,
            Scope = EditionScope.Internal,
        };

        var subs = new List<TenantSubscription>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = customerId,
                EditionId = commercialEdition.Id,
                Edition = commercialEdition,
                Status = SubscriptionStatus.Active,
                Type = SubscriptionType.Monthly,
                TotalAmount = 100m,
                TotalAmountUsd = 100m,
                Currency = Currency.USD,
                StartDate = DateTime.UtcNow.AddMonths(-6),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = TestScripeTenantId,
                EditionId = internalEdition.Id,
                Edition = internalEdition,
                Status = SubscriptionStatus.Active,
                Type = SubscriptionType.Lifetime,
                TotalAmount = 0m,
                TotalAmountUsd = 0m,
                Currency = Currency.EGP,
                StartDate = DateTime.UtcNow.AddMonths(-12),
            },
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetAllSubscriptionsAsync(Arg.Any<CancellationToken>()).Returns(subs);
        subRepo
            .GetCommercialSubscriptionsPagedAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<int?>(),
                1,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(subs);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetPagedAsync(1, 1000, null, false, null, false, Arg.Any<CancellationToken>())
            .Returns((new List<Edition> { commercialEdition, internalEdition }, 2));

        var resolver = ResolverWithScripeInternal(customerId);
        resolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [customerId] = new(customerId, "Al Ahly SC", "ALAHLY"),
                    [TestScripeTenantId] = new(
                        TestScripeTenantId,
                        "SCRIPE",
                        "SCRIPE",
                        IsInternal: true
                    ),
                }
            );

        var ltvHandler = new GetLtvByEditionQueryHandler(subRepo, editionRepo, _enc, resolver);
        var ltvResult = await ltvHandler.Handle(
            new GetLtvByEditionQuery(null),
            CancellationToken.None
        );
        ltvResult.IsSuccess.Should().BeTrue();
        ltvResult
            .Value.Editions.Select(e => e.EditionName)
            .Should()
            .NotContain(InternalTenantConstants.ScripeInternalEditionName);
        ltvResult.Value.Editions.Should().ContainSingle(e => e.EditionName == "sports-pro");

        ReportDocumentRequest? capturedExport = null;
        var docService = Substitute.For<IDocumentGenerationService>();
        docService
            .GenerateReportDocumentAsync(
                Arg.Do<ReportDocumentRequest>(d => capturedExport = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(new GeneratedDocumentFile([1, 2, 3], "text/csv", "subs.csv")));

        var exportHandler = new ExportSubscriptionsQueryHandler(
            subRepo,
            resolver,
            docService,
            FakeCurrentUser.SystemProtectedUser().WithId(Guid.NewGuid()),
            Substitute.For<ICurrencyExchangeService>()
        );
        var exportResult = await exportHandler.Handle(
            new ExportSubscriptionsQuery(Format: "csv"),
            CancellationToken.None
        );

        exportResult.IsSuccess.Should().BeTrue();
        capturedExport.Should().NotBeNull();
        capturedExport!.Model.KpiCards![0].Value.Should().Be("1");
        capturedExport
            .Model.Sections![0]
            .Rows.Should()
            .ContainSingle(r => r["tenantName"] == "Al Ahly SC");
        capturedExport
            .Model.Sections![0]
            .Rows.Select(r => r["editionName"])
            .Should()
            .NotContain(InternalTenantConstants.ScripeInternalEditionName);
    }

    // ── 4. AnalyticsSnapshotJob, TenantHealthScoreJob, Cohort & Health Queries ──

    [Theory]
    [InlineData(0, 0, 58)]
    [InlineData(1, 0, 76)]
    [InlineData(0, 1, 70)]
    [InlineData(1, 1, 76)]
    public async Task TenantHealthScoreJob_RecognizesEitherAccountFamilyAsActivity(
        int userLogins,
        int customerAccountLogins,
        int expectedHealthScore
    )
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connection)
            .Options;
        var tenantId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await using (var setup = CreateDb(options))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AnalyticsSnapshots.Add(
                new AnalyticsSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Month = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                    ActiveSubscriptions = 1,
                    UserLoginCount = userLogins,
                    CustomerAccountLoginCount = customerAccountLogins,
                }
            );
            await setup.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddScoped<IAnalyticsSnapshotRepository, AnalyticsSnapshotRepository>();
        services.AddSingleton(ResolverWithScripeInternal(tenantId));
        services.AddSingleton(Substitute.For<IMediator>());
        await using var provider = services.BuildServiceProvider();
        var job = new TenantHealthScoreJob(provider, NullLogger<TenantHealthScoreJob>.Instance);
        await job.ExecuteAsync(CancellationToken.None);

        // Payment and growth contribute 55. Activity adds 3, 15 or 21 depending on the login mix.
        await using var read = CreateDb(options);
        var score = await read.AnalyticsSnapshots.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(snapshot => snapshot.TenantId == tenantId)
            .Select(snapshot => snapshot.HealthScore)
            .SingleAsync();
        score.Should().Be((decimal)expectedHealthScore);
    }

    [Fact]
    public async Task AnalyticsSnapshotJob_AndHealthScoreJob_AndQueries_ExcludeInternalTenantAndEdition()
    {
        var connStr = $"Data Source=file:snap-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var customerId = Guid.NewGuid();
        var commercialEditionId = Guid.NewGuid();
        var internalEditionId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            await setupDb.Editions.AddRangeAsync(
                new Edition
                {
                    Id = commercialEditionId,
                    Name = "sports-pro",
                    Scope = EditionScope.Commercial,
                    AllowMonthly = true,
                },
                new Edition
                {
                    Id = internalEditionId,
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    Scope = EditionScope.Internal,
                    IsSystem = true,
                }
            );

            await setupDb.TenantSubscriptions.AddRangeAsync(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = currentMonthStart,
                    CreatedAt = currentMonthStart,
                    TotalAmount = 100m,
                    TotalAmountUsd = 100m,
                    Currency = Currency.USD,
                },
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    EditionId = internalEditionId,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = currentMonthStart,
                    CreatedAt = currentMonthStart,
                    TotalAmount = 0m,
                    TotalAmountUsd = 0m,
                    Currency = Currency.EGP,
                }
            );

            await setupDb.Invoices.AddRangeAsync(
                new Invoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    InvoiceNumber = "INV-CUST-1",
                    SequenceNumber = 1,
                    Status = InvoiceStatus.Paid,
                    Total = 100m,
                    PaidAt = now.AddMinutes(-5),
                },
                new Invoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    InvoiceNumber = "INV-INT-1",
                    SequenceNumber = 2,
                    Status = InvoiceStatus.Paid,
                    Total = 5000m,
                    PaidAt = now.AddMinutes(-5),
                }
            );

            await setupDb.SaveChangesAsync();
        }

        var activityResolver = Substitute.For<ITenantActivityResolver>();
        activityResolver
            .GetActivityBatchAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, TenantActivityInfo> { [customerId] = new(3, 5, 4, 5, 25) }
            );

        var tenantResolver = ResolverWithScripeInternal(customerId);
        var mediator = Substitute.For<IMediator>();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddScoped<IAnalyticsSnapshotRepository, AnalyticsSnapshotRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddSingleton(activityResolver);
        services.AddSingleton(tenantResolver);
        services.AddSingleton(mediator);
        await using var sp = services.BuildServiceProvider();

        var snapshotJob = new AnalyticsSnapshotJob(sp, NullLogger<AnalyticsSnapshotJob>.Instance);
        await snapshotJob.ExecuteAsync(CancellationToken.None);

        await using (var verifyDb = CreateDb(options))
        {
            var snapshots = await verifyDb
                .AnalyticsSnapshots.IgnoreQueryFilters()
                .AsNoTracking()
                .ToListAsync();
            snapshots.Select(s => s.TenantId).Should().NotContain(TestScripeTenantId);

            var aggregate = snapshots.FirstOrDefault(s => s.TenantId == Guid.Empty);
            aggregate.Should().NotBeNull();
            aggregate!.MrrEnd.Should().Be(100m);
            aggregate.TotalRevenue.Should().Be(100m);
            aggregate.ActiveSubscriptions.Should().Be(1);
        }

        // Seed a stale internal snapshot directly to verify TenantHealthScoreJob + Repositories/Queries ignore it
        await using (var staleDb = CreateDb(options))
        {
            await staleDb.AnalyticsSnapshots.AddAsync(
                new AnalyticsSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    Month = currentMonthStart,
                    ActiveSubscriptions = 0,
                    HealthScore = 0m,
                }
            );
            await staleDb.SaveChangesAsync();
        }

        var healthJob = new TenantHealthScoreJob(sp, NullLogger<TenantHealthScoreJob>.Instance);
        await healthJob.ExecuteAsync(CancellationToken.None);

        await mediator
            .DidNotReceive()
            .Publish(
                Arg.Is<TenantAtRiskEvent>(e => e.TenantId == TestScripeTenantId),
                Arg.Any<CancellationToken>()
            );

        await using var readDb = CreateDb(options);
        var snapshotRepo = new AnalyticsSnapshotRepository(readDb, tenantResolver);
        var trackedIds = await snapshotRepo.GetTrackedTenantIdsAsync(CancellationToken.None);
        trackedIds.Should().NotContain(TestScripeTenantId);

        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns((Guid?)null);

        var healthQueryHandler = new GetTenantHealthScoresQueryHandler(
            snapshotRepo,
            tenantResolver,
            _enc,
            permissions
        );
        var healthScores = await healthQueryHandler.Handle(
            new GetTenantHealthScoresQuery(1, 20, null, true, null, null),
            CancellationToken.None
        );
        healthScores.IsSuccess.Should().BeTrue();
        healthScores.Value.TotalCount.Should().Be(1);
        healthScores.Value.Items.Should().ContainSingle(i => i.TenantName == "Al Ahly SC");

        var cohortHandler = new GetCohortAnalysisQueryHandler(
            snapshotRepo,
            permissions,
            tenantResolver
        );
        var cohortResult = await cohortHandler.Handle(
            new GetCohortAnalysisQuery(
                currentMonthStart.AddMonths(-1),
                currentMonthStart.AddDays(1),
                null
            ),
            CancellationToken.None
        );
        cohortResult.IsSuccess.Should().BeTrue();
        cohortResult.Value.Cohorts.Sum(c => c.InitialCount).Should().Be(1);
    }

    // ── 5. EditionRolloutJob & Free-Edition Count Exclusion ────────────────────

    [Fact]
    public async Task EditionRolloutJob_SkipsInternalEdition_WhileApplyingCommercialRollout()
    {
        var connStr = $"Data Source=file:rollout-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var internalEditionId = Guid.NewGuid();
        var commercialEditionId = Guid.NewGuid();
        var internalVersionId = Guid.NewGuid();
        var commercialVersionId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var featureId = Guid.NewGuid();

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            await setupDb.Features.AddAsync(
                new Feature
                {
                    Id = featureId,
                    Name = "CRM.Enabled",
                    DisplayNameEn = "CRM",
                    DisplayNameAr = "CRM",
                    Module = "CRM",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "false",
                    IsSystem = true,
                }
            );

            await setupDb.Editions.AddRangeAsync(
                new Edition
                {
                    Id = internalEditionId,
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    Scope = EditionScope.Internal,
                    IsSystem = true,
                    CurrentVersion = 1,
                },
                new Edition
                {
                    Id = commercialEditionId,
                    Name = "sports-pro",
                    Scope = EditionScope.Commercial,
                    CurrentVersion = 1,
                }
            );

            var payload = JsonSerializer.Serialize(
                new Dictionary<string, string> { [featureId.ToString()] = "true" }
            );

            await setupDb.EditionVersions.AddRangeAsync(
                new EditionVersion
                {
                    Id = internalVersionId,
                    EditionId = internalEditionId,
                    VersionNumber = 2,
                    RolloutStrategy = RolloutStrategy.Scheduled,
                    Status = RolloutStatus.Pending,
                    ScheduledAt = DateTime.UtcNow.AddMinutes(-5),
                    FeatureValuesJson = payload,
                },
                new EditionVersion
                {
                    Id = commercialVersionId,
                    EditionId = commercialEditionId,
                    VersionNumber = 2,
                    RolloutStrategy = RolloutStrategy.Scheduled,
                    Status = RolloutStatus.Pending,
                    ScheduledAt = DateTime.UtcNow.AddMinutes(-5),
                    FeatureValuesJson = payload,
                }
            );

            await setupDb.TenantSubscriptions.AddRangeAsync(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    EditionId = internalEditionId,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = DateTime.UtcNow.AddDays(-1),
                },
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    EditionId = commercialEditionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    IsActive = true,
                    StartDate = DateTime.UtcNow.AddDays(-1),
                }
            );

            await setupDb.SaveChangesAsync();
        }

        var featureCache = Substitute.For<IFeatureCache>();
        var publisher = Substitute.For<IPublisher>();
        var tenantResolver = ResolverWithScripeInternal(customerId);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<EntitlementsDbContext>(_ => CreateDb(options));
        services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();
        services.AddScoped<IEditionRepository, EditionRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddSingleton(featureCache);
        services.AddSingleton(publisher);
        services.AddSingleton(tenantResolver);
        await using var sp = services.BuildServiceProvider();

        var job = new EditionRolloutJob(sp, NullLogger<EditionRolloutJob>.Instance);
        await job.ExecuteAsync(CancellationToken.None);

        await using var verifyDb = CreateDb(options);
        var internalVer = await verifyDb.EditionVersions.FirstAsync(v => v.Id == internalVersionId);
        internalVer.Status.Should().Be(RolloutStatus.Pending);

        var internalEdition = await verifyDb.Editions.FirstAsync(e => e.Id == internalEditionId);
        internalEdition.CurrentVersion.Should().Be(1);

        var commercialVer = await verifyDb.EditionVersions.FirstAsync(v =>
            v.Id == commercialVersionId
        );
        commercialVer.Status.Should().Be(RolloutStatus.Completed);

        featureCache.DidNotReceive().InvalidateTenant(TestScripeTenantId);
        featureCache.Received(1).InvalidateTenant(customerId);
    }

    [Fact]
    public async Task EditionRepository_CountFreeEditionsByCategoryAsync_ExcludesInternalScope()
    {
        var connStr = $"Data Source=file:ed-free-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var categoryId = Guid.NewGuid();
        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            await setupDb.EditionCategories.AddAsync(
                new EditionCategory
                {
                    Id = categoryId,
                    Name = "sports",
                    DisplayNameEn = "Sports",
                }
            );

            await setupDb.Editions.AddAsync(
                new Edition
                {
                    Id = Guid.NewGuid(),
                    Name = InternalTenantConstants.ScripeInternalEditionName,
                    EditionCategoryId = categoryId,
                    Scope = EditionScope.Internal,
                    AllowTrial = false,
                    AllowMonthly = false,
                    AllowYearly = false,
                    AllowLifetime = false,
                }
            );
            await setupDb.SaveChangesAsync();
        }

        await using var db = CreateDb(options);
        var repo = new EditionRepository(db);

        var freeCount = await repo.CountFreeEditionsByCategoryAsync(
            categoryId,
            excludeEditionId: null,
            CancellationToken.None
        );
        freeCount.Should().Be(0);
    }

    [Fact]
    public async Task ConnectAndCommissionRepositories_AndPlatformInvoices_ExcludeInternalTenants()
    {
        var connStr = $"Data Source=file:conn-comm-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connStr)
            .Options;

        var customerId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await using (var setupDb = CreateDb(options))
        {
            await setupDb.Database.EnsureCreatedAsync();

            await setupDb.TenantStripeAccounts.AddRangeAsync(
                new TenantStripeAccount
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    StripeAccountId = "acct_cust_1",
                    OnboardingStatus = ConnectOnboardingStatus.Complete,
                    ChargesEnabled = true,
                    PayoutsEnabled = true,
                },
                new TenantStripeAccount
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    StripeAccountId = "acct_int_stale",
                    OnboardingStatus = ConnectOnboardingStatus.Complete,
                    ChargesEnabled = true,
                    PayoutsEnabled = true,
                }
            );

            await setupDb.PlatformCommissions.AddRangeAsync(
                new PlatformCommission
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    StripePaymentIntentId = "pi_cust_1",
                    GrossAmount = 100m,
                    CommissionAmount = 10m,
                    CommissionRate = 0.10m,
                    NetAmount = 90m,
                    Status = CommissionStatus.Collected,
                    CreatedAt = now,
                },
                new PlatformCommission
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    StripePaymentIntentId = "pi_int_stale",
                    GrossAmount = 9999m,
                    CommissionAmount = 999m,
                    CommissionRate = 0.10m,
                    NetAmount = 9000m,
                    Status = CommissionStatus.Collected,
                    CreatedAt = now,
                }
            );

            await setupDb.Invoices.AddRangeAsync(
                new Invoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = customerId,
                    InvoiceNumber = "INV-PLAT-1",
                    SequenceNumber = 1,
                    Status = InvoiceStatus.Paid,
                    Total = 250m,
                    PaidAt = now,
                },
                new Invoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = TestScripeTenantId,
                    InvoiceNumber = "INV-PLAT-INT",
                    SequenceNumber = 2,
                    Status = InvoiceStatus.Paid,
                    Total = 8888m,
                    PaidAt = now,
                }
            );

            await setupDb.SaveChangesAsync();
        }

        var resolver = ResolverWithScripeInternal(customerId);

        // Customer context returns customer records only
        await using (var customerDb = CreateDb(options, customerId))
        {
            var connectRepo = new TenantStripeAccountRepository(customerDb, resolver);
            var (accounts, accountTotal) = await connectRepo.GetPagedAsync(1, 20);
            accountTotal.Should().Be(1);
            accounts.Should().ContainSingle(a => a.TenantId == customerId);
            var counts = await connectRepo.GetAccountStatusCountsAsync();
            counts.Total.Should().Be(1);
            counts.Active.Should().Be(1);

            var commRepo = new PlatformCommissionRepository(customerDb, resolver);
            var (commissions, commTotal) = await commRepo.GetAllPagedAsync(1, 20);
            commTotal.Should().Be(1);
            commissions.Should().ContainSingle(c => c.TenantId == customerId);
            var platStats = await commRepo.GetPlatformStatsAsync();
            platStats.TotalCommission.Should().Be(10m);
            platStats.ActiveTenants.Should().Be(1);
            var top = await commRepo.GetTopTenantsAsync(10);
            top.Should().ContainSingle(t => t.TenantId == customerId);

            var invRepo = new InvoiceRepository(customerDb, resolver);
            var (invoices, invTotal) = await invRepo.GetPagedByTenantAsync(
                null,
                null,
                1,
                20,
                CancellationToken.None
            );
            invTotal.Should().Be(1);
            invoices.Should().ContainSingle(i => i.TenantId == customerId);
        }

        // Even if ambient context is SCRIPE itself, commercial/platform queries exclude SCRIPE records
        await using (var scripeDb = CreateDb(options, TestScripeTenantId))
        {
            var connectRepo = new TenantStripeAccountRepository(scripeDb, resolver);
            var (accounts, accountTotal) = await connectRepo.GetPagedAsync(1, 20);
            accountTotal.Should().Be(0);
            accounts.Should().BeEmpty();
            var counts = await connectRepo.GetAccountStatusCountsAsync();
            counts.Total.Should().Be(0);

            var commRepo = new PlatformCommissionRepository(scripeDb, resolver);
            var (commissions, commTotal) = await commRepo.GetAllPagedAsync(1, 20);
            commTotal.Should().Be(0);
            commissions.Should().BeEmpty();
            var platStats = await commRepo.GetPlatformStatsAsync();
            platStats.TotalCommission.Should().Be(0m);
            platStats.ActiveTenants.Should().Be(0);
            var top = await commRepo.GetTopTenantsAsync(10);
            top.Should().BeEmpty();

            var invRepo = new InvoiceRepository(scripeDb, resolver);
            var (invoices, invTotal) = await invRepo.GetPagedByTenantAsync(
                null,
                null,
                1,
                20,
                CancellationToken.None
            );
            invTotal.Should().Be(0);
            invoices.Should().BeEmpty();
        }
    }
}
