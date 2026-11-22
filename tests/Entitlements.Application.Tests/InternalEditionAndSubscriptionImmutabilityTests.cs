using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.ReferenceData;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CancelStripeSubscription;
using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;
using Entitlements.Application.Commands.Editions.DeleteEdition;
using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Entitlements.Application.Commands.Editions.UpdateEdition;
using Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Application.Commands.Pricing.ChangeCurrency;
using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Application.Commands.Subscriptions.CancelPendingSignupCheckout;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Application.DTOs;
using Entitlements.Application.Mapping;
using Entitlements.Application.Projections;
using Entitlements.Application.Queries.Editions.GetEditionById;
using Entitlements.Application.Queries.Editions.GetEditions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Providers;
using Entitlements.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Security and immutability tests covering:
/// 1. Entitlements soft-delete cleanup exclusion of internal editions and internal tenant records
/// 2. Subscription revocation access control for Platform Root and internal tenant protection
/// 3. Full subscription lifecycle and billing command protection
/// 4. Secondary edition mutation guards and Stripe catalog sync exclusion
/// 5. Customer-facing picker exclusion versus Platform Root catalog visibility and Scope mapping
/// </summary>
public sealed class InternalEditionAndSubscriptionImmutabilityTests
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
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.notFound");
        l.AlreadyExists(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.alreadyExists");
        return l;
    }

    private static ITenantInfoResolver InternalResolver()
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
        return resolver;
    }

    private static Edition BuildInternalEdition(Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = InternalTenantConstants.ScripeInternalEditionName,
            DisplayNameEn = "SCRIPE Internal",
            IsSystem = true,
            Scope = EditionScope.Internal,
            AllowMonthly = false,
            AllowYearly = false,
            AllowLifetime = true,
            AllowTrial = false,
            IsSelfServiceEnabled = false,
            IsContactSalesOnly = false,
        };

    private static Edition BuildCommercialEdition(Guid? id = null, string name = "sports-pro") =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            DisplayNameEn = "Sports Pro",
            IsSystem = true,
            Scope = EditionScope.Commercial,
            AllowMonthly = true,
            AllowYearly = true,
            AllowLifetime = true,
            AllowTrial = true,
            TrialDurationDays = 14,
            IsSelfServiceEnabled = true,
        };

    private static PostgreSqlEntitlementsDbContext CreateSqliteDb(
        SqliteConnection conn,
        ICurrentUser? currentUser = null
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(conn)
            .Options;
        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
    }

    // ── 1. EntitlementsSoftDeleteCleanupJob Exclusions ─────────────────────────

    /// <summary>
    /// Verifies that the Entitlements soft-delete cleanup job preserves internal editions and internal tenant records while purging expired commercial records.
    /// </summary>
    [Fact]
    public async Task EntitlementsSoftDeleteCleanupJob_PreservesInternalEditionAndScripeRecords_WhilePurgingExpiredCommercial()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var db = CreateSqliteDb(conn);
        await db.Database.EnsureCreatedAsync();

        var staleDeletedAt = DateTime.UtcNow.AddDays(-60);
        var customerTenantId = Guid.NewGuid();
        var internalEdition = BuildInternalEdition();
        internalEdition.IsDeleted = true;
        internalEdition.DeletedAt = staleDeletedAt;

        var commercialEdition = BuildCommercialEdition();
        commercialEdition.IsDeleted = true;
        commercialEdition.DeletedAt = staleDeletedAt;

        var feature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "Venue.MaxResources",
            DefaultValue = "5",
            Module = "Venue",
        };
        db.Features.Add(feature);
        db.Editions.AddRange(internalEdition, commercialEdition);

        var internalSubId = Guid.NewGuid();
        var commercialSubId = Guid.NewGuid();
        db.TenantSubscriptions.AddRange(
            new TenantSubscription
            {
                Id = internalSubId,
                TenantId = TestScripeTenantId,
                EditionId = internalEdition.Id,
                Type = SubscriptionType.Lifetime,
                Status = SubscriptionStatus.Active,
                StartDate = staleDeletedAt,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new TenantSubscription
            {
                Id = commercialSubId,
                TenantId = customerTenantId,
                EditionId = commercialEdition.Id,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Canceled,
                StartDate = staleDeletedAt,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.EditionFeatures.AddRange(
            new EditionFeature
            {
                Id = Guid.NewGuid(),
                EditionId = internalEdition.Id,
                FeatureId = feature.Id,
                Value = "-1",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new EditionFeature
            {
                Id = Guid.NewGuid(),
                EditionId = commercialEdition.Id,
                FeatureId = feature.Id,
                Value = "10",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.EditionPrices.AddRange(
            new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = internalEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 0m,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = commercialEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 99m,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.EditionVersions.AddRange(
            new EditionVersion
            {
                Id = Guid.NewGuid(),
                EditionId = internalEdition.Id,
                VersionNumber = 1,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new EditionVersion
            {
                Id = Guid.NewGuid(),
                EditionId = commercialEdition.Id,
                VersionNumber = 1,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.EditionPromotions.AddRange(
            new EditionPromotion
            {
                Id = Guid.NewGuid(),
                EditionId = internalEdition.Id,
                Name = "InternalPromo",
                Type = PromotionType.Percentage,
                DiscountValue = 10,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new EditionPromotion
            {
                Id = Guid.NewGuid(),
                EditionId = commercialEdition.Id,
                Name = "CommercialPromo",
                Type = PromotionType.Percentage,
                DiscountValue = 10,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        db.TenantFeatureOverrides.AddRange(
            new TenantFeatureOverride
            {
                Id = Guid.NewGuid(),
                TenantId = TestScripeTenantId,
                FeatureId = feature.Id,
                Value = "true",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new TenantFeatureOverride
            {
                Id = Guid.NewGuid(),
                TenantId = customerTenantId,
                FeatureId = feature.Id,
                Value = "false",
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        var scripeInvoiceId = Guid.NewGuid();
        var customerInvoiceId = Guid.NewGuid();
        await db.SaveChangesAsync();

        // Invoice.SequenceNumber is ValueGeneratedOnAdd (non-PK INTEGER in SQLite), so insert directly for relational purge testing
        await db.Database.ExecuteSqlInterpolatedAsync(
            $@"
INSERT INTO invoices (id, tenant_id, subscription_id, invoice_number, sequence_number, currency, billing_cycle, sub_total, discount_amount, tax_amount, total, status, created_at, is_deleted, deleted_at, is_active)
VALUES ({scripeInvoiceId}, {TestScripeTenantId}, {internalSubId}, 'INV-INT-1', 1, 'USD', 'Monthly', 0, 0, 0, 0, 'Paid', {staleDeletedAt}, 1, {staleDeletedAt}, 1),
       ({customerInvoiceId}, {customerTenantId}, {commercialSubId}, 'INV-CUST-1', 2, 'USD', 'Monthly', 99, 0, 0, 99, 'Paid', {staleDeletedAt}, 1, {staleDeletedAt}, 1);"
        );

        db.QuotaCounters.AddRange(
            new QuotaCounter
            {
                Id = Guid.NewGuid(),
                TenantId = TestScripeTenantId,
                ResourceType = "admin",
                Max = -1,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            },
            new QuotaCounter
            {
                Id = Guid.NewGuid(),
                TenantId = customerTenantId,
                ResourceType = "admin",
                Max = 5,
                IsDeleted = true,
                DeletedAt = staleDeletedAt,
            }
        );

        await db.SaveChangesAsync();

        var job = new EntitlementsSoftDeleteCleanupJob(
            db,
            Options.Create(new SoftDeleteCleanupOptions { RetentionDays = 30, BatchSize = 500 }),
            NullLogger<EntitlementsSoftDeleteCleanupJob>.Instance
        );

        await job.ExecuteAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        // Internal edition + children + SCRIPE tenant records MUST be preserved
        (await db.Editions.IgnoreQueryFilters().AnyAsync(e => e.Id == internalEdition.Id))
            .Should()
            .BeTrue();
        (
            await db
                .EditionFeatures.IgnoreQueryFilters()
                .AnyAsync(ef => ef.EditionId == internalEdition.Id)
        )
            .Should()
            .BeTrue();
        (
            await db
                .EditionPrices.IgnoreQueryFilters()
                .AnyAsync(ep => ep.EditionId == internalEdition.Id)
        )
            .Should()
            .BeTrue();
        (
            await db
                .EditionVersions.IgnoreQueryFilters()
                .AnyAsync(ev => ev.EditionId == internalEdition.Id)
        )
            .Should()
            .BeTrue();
        (
            await db
                .EditionPromotions.IgnoreQueryFilters()
                .AnyAsync(ep => ep.EditionId == internalEdition.Id)
        )
            .Should()
            .BeTrue();
        (await db.TenantSubscriptions.IgnoreQueryFilters().AnyAsync(s => s.Id == internalSubId))
            .Should()
            .BeTrue();
        (
            await db
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .AnyAsync(o => o.TenantId == TestScripeTenantId)
        )
            .Should()
            .BeTrue();
        (await db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.Id == scripeInvoiceId))
            .Should()
            .BeTrue();
        (
            await db
                .QuotaCounters.IgnoreQueryFilters()
                .AnyAsync(q => q.TenantId == TestScripeTenantId)
        )
            .Should()
            .BeTrue();

        // Commercial soft-deleted entities MUST be purged
        (await db.Editions.IgnoreQueryFilters().AnyAsync(e => e.Id == commercialEdition.Id))
            .Should()
            .BeFalse();
        (
            await db
                .EditionFeatures.IgnoreQueryFilters()
                .AnyAsync(ef => ef.EditionId == commercialEdition.Id)
        )
            .Should()
            .BeFalse();
        (
            await db
                .EditionPrices.IgnoreQueryFilters()
                .AnyAsync(ep => ep.EditionId == commercialEdition.Id)
        )
            .Should()
            .BeFalse();
        (
            await db
                .EditionVersions.IgnoreQueryFilters()
                .AnyAsync(ev => ev.EditionId == commercialEdition.Id)
        )
            .Should()
            .BeFalse();
        (
            await db
                .EditionPromotions.IgnoreQueryFilters()
                .AnyAsync(ep => ep.EditionId == commercialEdition.Id)
        )
            .Should()
            .BeFalse();
        (await db.TenantSubscriptions.IgnoreQueryFilters().AnyAsync(s => s.Id == commercialSubId))
            .Should()
            .BeFalse();
        (
            await db
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .AnyAsync(o => o.TenantId == customerTenantId)
        )
            .Should()
            .BeFalse();
        (await db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.Id == customerInvoiceId))
            .Should()
            .BeFalse();
        (await db.QuotaCounters.IgnoreQueryFilters().AnyAsync(q => q.TenantId == customerTenantId))
            .Should()
            .BeFalse();
    }

    // ── 2. RevokeSubscription Null-Guid Fix & Internal Protection ──────────────

    /// <summary>
    /// Verifies that Platform Root callers with a <see langword="null"/> tenant ID can revoke a commercial subscription.
    /// </summary>
    [Fact]
    public async Task RevokeSubscription_PlatformRootWithNullTenantId_CanRevokeCommercialSubscription()
    {
        var customerTenantId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var commercialEdition = BuildCommercialEdition();
        var sub = new TenantSubscription
        {
            Id = subId,
            TenantId = customerTenantId,
            EditionId = commercialEdition.Id,
            Type = SubscriptionType.AddOn,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetByIdAsync(subId, Arg.Any<CancellationToken>()).Returns(sub);
        subRepo.GetAllForTenantAsync(customerTenantId, Arg.Any<CancellationToken>()).Returns([]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);

        var handler = new RevokeSubscriptionCommandHandler(
            subRepo,
            _enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IFeatureOverrideRepository>(),
            currentUser
        );

        var result = await handler.Handle(
            new RevokeSubscriptionCommand(_enc.Encrypt(subId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        sub.Status.Should().Be(SubscriptionStatus.Canceled);
    }

    /// <summary>
    /// Verifies that revoking another commercial tenant's subscription without authorization still returns forbidden.
    /// </summary>
    [Fact]
    public async Task RevokeSubscription_ForOtherTenant_StillReturnsForbidden()
    {
        var subId = Guid.NewGuid();
        var sub = new TenantSubscription
        {
            Id = subId,
            TenantId = Guid.NewGuid(),
            EditionId = Guid.NewGuid(),
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetByIdAsync(subId, Arg.Any<CancellationToken>()).Returns(sub);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());

        var handler = new RevokeSubscriptionCommandHandler(
            subRepo,
            _enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IFeatureOverrideRepository>(),
            currentUser
        );

        var result = await handler.Handle(
            new RevokeSubscriptionCommand(_enc.Encrypt(subId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    /// <summary>
    /// Verifies that revoking an internal tenant's subscription is forbidden.
    /// </summary>
    [Fact]
    public async Task RevokeSubscription_ForInternalTenant_ReturnsForbidden()
    {
        var subId = Guid.NewGuid();
        var sub = new TenantSubscription
        {
            Id = subId,
            TenantId = TestScripeTenantId,
            EditionId = Guid.NewGuid(),
            Type = SubscriptionType.Lifetime,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetByIdAsync(subId, Arg.Any<CancellationToken>()).Returns(sub);
        var uow = Substitute.For<IEntitlementsUnitOfWork>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);

        var handler = new RevokeSubscriptionCommandHandler(
            subRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IFeatureOverrideRepository>(),
            currentUser,
            tenantInfoResolver: InternalResolver()
        );

        var result = await handler.Handle(
            new RevokeSubscriptionCommand(_enc.Encrypt(subId)),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        sub.Status.Should().Be(SubscriptionStatus.Active);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    // ── 3. Subscription Lifecycle & Billing Immunity ───────────────────────────

    /// <summary>
    /// Verifies that assigning editions to an internal tenant or assigning an internal edition is rejected.
    /// </summary>
    [Fact]
    public async Task AssignEdition_RejectsInternalTenantAndInternalEdition()
    {
        var internalEdition = BuildInternalEdition();
        var commercialEdition = BuildCommercialEdition();
        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetByIdAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);
        editionRepo
            .GetWithFeaturesAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetWithFeaturesAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        var uow = Substitute.For<IEntitlementsUnitOfWork>();

        var handler = new AssignEditionCommandHandler(
            Substitute.For<ISubscriptionRepository>(),
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IEditionConstraintValidator>(),
            Substitute.For<ITenantHierarchyService>(),
            currentUser,
            Substitute.For<ITenantResourceCountProvider>(),
            Substitute.For<ITrialSnapshotRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IEditionPromotionRepository>(),
            Substitute.For<ICurrencyExchangeService>(),
            Substitute.For<IEmailQueue>(),
            Substitute.For<ITenantAdminEmailResolver>(),
            Substitute.For<ITenantUrlResolver>(),
            NullLogger<AssignEditionCommandHandler>.Instance,
            tenantInfoResolver: InternalResolver()
        );

        // 1. Commercial tenant assigned internal edition -> blocked
        var assignInternalToCustomer = await handler.Handle(
            new AssignEditionCommand(
                _enc.Encrypt(Guid.NewGuid()),
                _enc.Encrypt(internalEdition.Id),
                SubscriptionType.Lifetime,
                null,
                SkipPayment: true
            ),
            CancellationToken.None
        );
        assignInternalToCustomer.IsFailure.Should().BeTrue();
        assignInternalToCustomer.Error.Type.Should().Be(ErrorType.Forbidden);

        // 2. Internal SCRIPE tenant assigned commercial edition -> blocked
        var assignCommercialToInternal = await handler.Handle(
            new AssignEditionCommand(
                _enc.Encrypt(TestScripeTenantId),
                _enc.Encrypt(commercialEdition.Id),
                SubscriptionType.Monthly,
                DateTime.UtcNow.AddDays(30),
                SkipPayment: true
            ),
            CancellationToken.None
        );
        assignCommercialToInternal.IsFailure.Should().BeTrue();
        assignCommercialToInternal.Error.Type.Should().Be(ErrorType.Forbidden);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that changing an internal tenant's edition or switching to an internal target edition is rejected.
    /// </summary>
    [Fact]
    public async Task ChangeEdition_RejectsInternalTenantOrInternalTargetEdition()
    {
        var internalEdition = BuildInternalEdition();
        var commercialEdition = BuildCommercialEdition();
        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetByIdAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);
        editionRepo
            .GetWithFeaturesAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetWithFeaturesAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        var uow = Substitute.For<IEntitlementsUnitOfWork>();

        var handler = new ChangeEditionCommandHandler(
            Substitute.For<ISubscriptionRepository>(),
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IEditionConstraintValidator>(),
            Substitute.For<ITenantHierarchyService>(),
            currentUser,
            Substitute.For<ITenantResourceCountProvider>(),
            Substitute.For<ITrialSnapshotRepository>(),
            Substitute.For<IDowngradeImpactValidator>(),
            Substitute.For<IOverflowPolicyExecutor>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IEditionPromotionRepository>(),
            Substitute.For<IFeatureOverrideRepository>(),
            Substitute.For<ICurrencyExchangeService>(),
            NullLogger<ChangeEditionCommandHandler>.Instance,
            tenantInfoResolver: InternalResolver()
        );

        var r1 = await handler.Handle(
            new ChangeEditionCommand(
                _enc.Encrypt(TestScripeTenantId),
                _enc.Encrypt(commercialEdition.Id),
                SubscriptionType.Monthly,
                SkipPayment: true
            ),
            CancellationToken.None
        );
        r1.IsFailure.Should().BeTrue();
        r1.Error.Type.Should().Be(ErrorType.Forbidden);

        var r2 = await handler.Handle(
            new ChangeEditionCommand(
                _enc.Encrypt(Guid.NewGuid()),
                _enc.Encrypt(internalEdition.Id),
                SubscriptionType.Lifetime,
                SkipPayment: true
            ),
            CancellationToken.None
        );
        r2.IsFailure.Should().BeTrue();
        r2.Error.Type.Should().Be(ErrorType.Forbidden);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that renew, convert trial, suspend, cancel, resume, change currency, and billing commands all block internal tenants.
    /// </summary>
    [Fact]
    public async Task RenewConvertSuspendCancelResumeChangeCurrencyAndBillingCommands_BlockInternalTenant()
    {
        var tenantId = TestScripeTenantId;
        var encTenantId = _enc.Encrypt(tenantId);
        var internalEdition = BuildInternalEdition();
        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = internalEdition.Id,
            Edition = internalEdition,
            Type = SubscriptionType.Trial,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            Currency = Currency.EGP,
            GatewayCustomerId = "cus_internal",
            GatewaySubscriptionId = "sub_internal",
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>()).Returns(sub);
        subRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
        subRepo.GetAllForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([sub]);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);

        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var pricing = Substitute.For<ISubscriptionPricingService>();
        var fallback = Substitute.For<IFallbackDowngradeService>();
        var gatewayResolver = Substitute.For<IPaymentGatewayResolver>();

        var internalResolver = InternalResolver();

        var renewRes = await new RenewSubscriptionCommandHandler(
            subRepo,
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            pricing,
            tenantInfoResolver: internalResolver
        ).Handle(
            new RenewSubscriptionCommand(encTenantId, SubscriptionType.Monthly),
            CancellationToken.None
        );
        renewRes.IsFailure.Should().BeTrue();
        renewRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var convertRes = await new ConvertTrialCommandHandler(
            subRepo,
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            pricing,
            tenantInfoResolver: internalResolver
        ).Handle(
            new ConvertTrialCommand(encTenantId, SubscriptionType.Monthly),
            CancellationToken.None
        );
        convertRes.IsFailure.Should().BeTrue();
        convertRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var suspendRes = await new SuspendSubscriptionCommandHandler(
            subRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            NullLogger<SuspendSubscriptionCommandHandler>.Instance,
            fallback,
            tenantInfoResolver: internalResolver
        ).Handle(new SuspendSubscriptionCommand(encTenantId, "test"), CancellationToken.None);
        suspendRes.IsFailure.Should().BeTrue();
        suspendRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var cancelRes = await new CancelSubscriptionCommandHandler(
            subRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            NullLogger<CancelSubscriptionCommandHandler>.Instance,
            fallback,
            Substitute.For<IEditionPromotionRepository>(),
            Substitute.For<IFeatureOverrideRepository>(),
            tenantInfoResolver: internalResolver
        ).Handle(new CancelSubscriptionCommand(encTenantId, "test"), CancellationToken.None);
        cancelRes.IsFailure.Should().BeTrue();
        cancelRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var resumeRes = await new ResumeSubscriptionCommandHandler(
            subRepo,
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            NullLogger<ResumeSubscriptionCommandHandler>.Instance,
            pricing,
            Substitute.For<IFeatureOverrideRepository>(),
            tenantInfoResolver: internalResolver
        ).Handle(new ResumeSubscriptionCommand(encTenantId), CancellationToken.None);
        resumeRes.IsFailure.Should().BeTrue();
        resumeRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var currencyRes = await new ChangeCurrencyCommandHandler(
            subRepo,
            pricing,
            _enc,
            uow,
            CreateLocalizer(),
            NullLogger<ChangeCurrencyCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        ).Handle(new ChangeCurrencyCommand(encTenantId, Currency.USD), CancellationToken.None);
        currencyRes.IsFailure.Should().BeTrue();
        currencyRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var payLinkRes = await new CreatePaymentLinkCommandHandler(
            gatewayResolver,
            editionRepo,
            subRepo,
            pricing,
            _enc,
            CreateLocalizer(),
            tenantInfoResolver: internalResolver
        ).Handle(
            new CreatePaymentLinkCommand(
                encTenantId,
                _enc.Encrypt(internalEdition.Id),
                "Monthly",
                "USD"
            ),
            CancellationToken.None
        );
        payLinkRes.IsFailure.Should().BeTrue();
        payLinkRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var checkoutRes = await new CreateCheckoutSessionCommandHandler(
            gatewayResolver,
            subRepo,
            Substitute.For<IEditionPriceRepository>(),
            _enc,
            uow,
            Substitute.For<IQrCodeService>(),
            Substitute.For<IEmailSender>(),
            Options.Create(new BrandingSettings()),
            NullLogger<CreateCheckoutSessionCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        ).Handle(
            new CreateCheckoutSessionCommand(
                encTenantId,
                _enc.Encrypt(internalEdition.Id),
                "Monthly",
                "USD",
                null,
                "https://ok",
                "https://cancel"
            ),
            CancellationToken.None
        );
        checkoutRes.IsFailure.Should().BeTrue();
        checkoutRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var cancelStripeRes = await new CancelStripeSubscriptionCommandHandler(
            gatewayResolver,
            subRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            editionRepo,
            NullLogger<CancelStripeSubscriptionCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        ).Handle(new CancelStripeSubscriptionCommand(encTenantId, true), CancellationToken.None);
        cancelStripeRes.IsFailure.Should().BeTrue();
        cancelStripeRes.Error.Type.Should().Be(ErrorType.Forbidden);

        var portalRes = await new CreateBillingPortalCommandHandler(
            gatewayResolver,
            subRepo,
            _enc,
            NullLogger<CreateBillingPortalCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        ).Handle(
            new CreateBillingPortalCommand(encTenantId, "https://return"),
            CancellationToken.None
        );
        portalRes.IsFailure.Should().BeTrue();
        portalRes.Error.Type.Should().Be(ErrorType.Forbidden);

        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that self-service signup checkout and edition assignment reject internal editions.
    /// </summary>
    [Fact]
    public async Task CreateSignupCheckoutSession_And_AssignEditionSelfService_RejectInternalEdition()
    {
        var internalEdition = BuildInternalEdition();
        internalEdition.IsSelfServiceEnabled = true; // even if misconfigured!
        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);

        var handler = new CreateSignupCheckoutSessionCommandHandler(
            Substitute.For<IPendingSignupSessionRepository>(),
            editionRepo,
            Substitute.For<IEditionPriceRepository>(),
            _enc,
            Substitute.For<IPaymentGatewayResolver>(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            Options.Create(new SignupSettings()),
            Options.Create(new BrandingSettings()),
            NullLogger<CreateSignupCheckoutSessionCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new CreateSignupCheckoutSessionCommand(
                _enc.Encrypt(internalEdition.Id),
                "monthly",
                "USD",
                "test@example.com",
                "Test Co"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    /// <summary>
    /// Verifies that permission resync rejects revoked or commercial subscriptions on an internal tenant while allowing active internal resync.
    /// </summary>
    [Fact]
    public async Task ResyncTenantPermissions_BlocksRevokedOrCommercialStateOnInternalTenant_AllowsActiveInternalResync()
    {
        var tenantId = TestScripeTenantId;
        var encTenantId = _enc.Encrypt(tenantId);
        var commercialEdition = BuildCommercialEdition();
        var internalEdition = BuildInternalEdition();

        var subRepo = Substitute.For<ISubscriptionRepository>();
        var editionRepo = Substitute.For<IEditionRepository>();
        var publisher = Substitute.For<IPublisher>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());

        var handler = new ResyncTenantPermissionsCommandHandler(
            subRepo,
            editionRepo,
            _enc,
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            currentUser,
            NullLogger<ResyncTenantPermissionsCommandHandler>.Instance,
            tenantInfoResolver: InternalResolver()
        );

        // Case 1: Internal tenant pointing to commercial edition -> blocked
        subRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EditionId = commercialEdition.Id,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    StartDate = DateTime.UtcNow,
                }
            );
        editionRepo
            .GetWithFeaturesAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);

        var badResync = await handler.Handle(
            new ResyncTenantPermissionsCommand(encTenantId),
            CancellationToken.None
        );
        badResync.IsFailure.Should().BeTrue();
        badResync.Error.Type.Should().Be(ErrorType.Forbidden);

        // Case 2: Valid active scripe-internal subscription -> succeeds without revocation
        subRepo
            .GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EditionId = internalEdition.Id,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Lifetime,
                    StartDate = DateTime.UtcNow,
                }
            );
        editionRepo
            .GetWithFeaturesAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);

        var okResync = await handler.Handle(
            new ResyncTenantPermissionsCommand(encTenantId),
            CancellationToken.None
        );
        okResync.IsSuccess.Should().BeTrue();
    }

    // ── 4. Secondary Edition Mutations & Stripe Catalog Sync ─────────────────

    /// <summary>
    /// Verifies that all secondary edition update, version, feature, pricing, and promotion handlers block mutating internal editions with forbidden.
    /// </summary>
    [Fact]
    public async Task AllSecondaryEditionMutations_BlockInternalEdition_WithForbidden()
    {
        var internalEdition = BuildInternalEdition();
        var featureId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var promoId = Guid.NewGuid();
        internalEdition.Versions.Add(
            new EditionVersion
            {
                Id = versionId,
                EditionId = internalEdition.Id,
                VersionNumber = 1,
                Status = RolloutStatus.Draft,
            }
        );

        var encEditionId = _enc.Encrypt(internalEdition.Id);
        var encFeatureId = _enc.Encrypt(featureId);
        var encVersionId = _enc.Encrypt(versionId);
        var encPromoId = _enc.Encrypt(promoId);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetWithFeaturesAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetWithFeaturesTrackedAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetWithFeaturesAndVersionsTrackedAsync(
                internalEdition.Id,
                Arg.Any<CancellationToken>()
            )
            .Returns(internalEdition);
        editionRepo
            .ExistsAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Edition, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .ExistsAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Feature, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var promoRepo = Substitute.For<IEditionPromotionRepository>();
        promoRepo
            .GetByIdAsync(promoId, Arg.Any<CancellationToken>())
            .Returns(
                new EditionPromotion
                {
                    Id = promoId,
                    EditionId = internalEdition.Id,
                    Name = "Promo",
                }
            );

        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());

        var rUpdate = await new UpdateEditionCommandHandler(
            editionRepo,
            _enc,
            uow,
            CreateLocalizer()
        ).Handle(
            new UpdateEditionCommand(
                encEditionId,
                "hijack",
                "Hijack",
                null,
                null,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );
        rUpdate.IsFailure.Should().BeTrue();
        rUpdate.Error.Type.Should().Be(ErrorType.Forbidden);

        var rDelete = await new DeleteEditionCommandHandler(
            editionRepo,
            _enc,
            uow,
            CreateLocalizer(),
            Substitute.For<ISubscriptionRepository>()
        ).Handle(new DeleteEditionCommand(encEditionId), CancellationToken.None);
        rDelete.IsFailure.Should().BeTrue();
        rDelete.Error.Type.Should().Be(ErrorType.Forbidden);

        var rPrices = await new SetEditionPricesCommandHandler(
            Substitute.For<IEditionPriceRepository>(),
            editionRepo,
            _enc,
            uow,
            CreateLocalizer(),
            NullLogger<SetEditionPricesCommandHandler>.Instance
        ).Handle(
            new SetEditionPricesCommand(
                encEditionId,
                [new EditionPriceEntry(Currency.USD, BillingCycle.Monthly, 10m)]
            ),
            CancellationToken.None
        );
        rPrices.IsFailure.Should().BeTrue();
        rPrices.Error.Type.Should().Be(ErrorType.Forbidden);

        var rSetFeat = await new SetEditionFeatureCommandHandler(
            editionRepo,
            featureRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            CreateLocalizer()
        ).Handle(
            new SetEditionFeatureCommand(encEditionId, encFeatureId, "10"),
            CancellationToken.None
        );
        rSetFeat.IsFailure.Should().BeTrue();
        rSetFeat.Error.Type.Should().Be(ErrorType.Forbidden);

        var rRemoveFeat = await new RemoveEditionFeatureCommandHandler(
            editionRepo,
            featureRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            CreateLocalizer()
        ).Handle(
            new RemoveEditionFeatureCommand(encEditionId, encFeatureId),
            CancellationToken.None
        );
        rRemoveFeat.IsFailure.Should().BeTrue();
        rRemoveFeat.Error.Type.Should().Be(ErrorType.Forbidden);

        var rDirectApply = await new DirectApplyEditionFeaturesCommandHandler(
            editionRepo,
            featureRepo,
            Substitute.For<ISubscriptionRepository>(),
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            currentUser,
            Substitute.For<ITenantHierarchyService>(),
            NullLogger<DirectApplyEditionFeaturesCommandHandler>.Instance
        ).Handle(
            new DirectApplyEditionFeaturesCommand(
                encEditionId,
                new Dictionary<string, string> { ["Venue.MaxResources"] = "1" }
            ),
            CancellationToken.None
        );
        rDirectApply.IsFailure.Should().BeTrue();
        rDirectApply.Error.Type.Should().Be(ErrorType.Forbidden);

        var rCreateVer = await new CreateEditionVersionCommandHandler(
            editionRepo,
            _enc,
            uow,
            CreateLocalizer(),
            currentUser
        ).Handle(new CreateEditionVersionCommand(encEditionId, "note"), CancellationToken.None);
        rCreateVer.IsFailure.Should().BeTrue();
        rCreateVer.Error.Type.Should().Be(ErrorType.Forbidden);

        var rPubVer = await new PublishEditionVersionCommandHandler(
            editionRepo,
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IEditionPriceRepository>(),
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            currentUser,
            Substitute.For<ITenantHierarchyService>(),
            NullLogger<PublishEditionVersionCommandHandler>.Instance
        ).Handle(
            new PublishEditionVersionCommand(encEditionId, encVersionId, "Immediate", null, null),
            CancellationToken.None
        );
        rPubVer.IsFailure.Should().BeTrue();
        rPubVer.Error.Type.Should().Be(ErrorType.Forbidden);

        var rCancelVer = await new CancelEditionVersionCommandHandler(
            editionRepo,
            _enc,
            uow,
            CreateLocalizer()
        ).Handle(
            new CancelEditionVersionCommand(encEditionId, encVersionId),
            CancellationToken.None
        );
        rCancelVer.IsFailure.Should().BeTrue();
        rCancelVer.Error.Type.Should().Be(ErrorType.Forbidden);

        var rCreatePromo = await new CreateEditionPromotionCommandHandler(
            promoRepo,
            editionRepo,
            _enc,
            uow,
            CreateLocalizer()
        ).Handle(
            new CreateEditionPromotionCommand(
                encEditionId,
                "P",
                null,
                "Percentage",
                10,
                null,
                "Once",
                null,
                30,
                null,
                "CODE",
                true,
                null,
                null,
                null,
                false
            ),
            CancellationToken.None
        );
        rCreatePromo.IsFailure.Should().BeTrue();
        rCreatePromo.Error.Type.Should().Be(ErrorType.Forbidden);

        var rUpdatePromo = await new UpdateEditionPromotionCommandHandler(
            promoRepo,
            editionRepo,
            _enc,
            uow,
            CreateLocalizer()
        ).Handle(
            new UpdateEditionPromotionCommand(encPromoId, "P2", null, true, null, null),
            CancellationToken.None
        );
        rUpdatePromo.IsFailure.Should().BeTrue();
        rUpdatePromo.Error.Type.Should().Be(ErrorType.Forbidden);

        var rDeletePromo = await new DeleteEditionPromotionCommandHandler(
            promoRepo,
            _enc,
            uow,
            CreateLocalizer(),
            editionRepo
        ).Handle(new DeleteEditionPromotionCommand(encPromoId), CancellationToken.None);
        rDeletePromo.IsFailure.Should().BeTrue();
        rDeletePromo.Error.Type.Should().Be(ErrorType.Forbidden);

        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    /// <summary>
    /// Verifies that Stripe catalog synchronization marks internal edition promotions as non-syncable and skips syncing internal editions.
    /// </summary>
    [Fact]
    public async Task StripeCatalogSyncService_MarksInternalEditionPromotionsNotSyncable_AndSkipsStripe()
    {
        var internalEdition = BuildInternalEdition();
        internalEdition.IsSelfServiceEnabled = true; // even if misconfigured

        var promo = new EditionPromotion
        {
            Id = Guid.NewGuid(),
            EditionId = internalEdition.Id,
            Name = "Internal Promo",
            Type = PromotionType.Percentage,
            DiscountValue = 20,
            IsActive = true,
            SyncStatus = PromoSyncStatus.Pending,
        };

        var promoRepo = Substitute.For<IEditionPromotionRepository>();
        promoRepo.GetByIdAsync(promo.Id, Arg.Any<CancellationToken>()).Returns(promo);
        promoRepo
            .GetByEditionAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns([promo]);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetPagedAsync(1, 500, null, false, null, false, Arg.Any<CancellationToken>())
            .Returns((new List<Edition> { internalEdition }, 1));

        var uow = Substitute.For<IEntitlementsUnitOfWork>();
        var svc = new StripeCatalogSyncService(
            promoRepo,
            editionRepo,
            uow,
            Options.Create(new StripeSettings { SecretKey = "" }),
            NullLogger<StripeCatalogSyncService>.Instance
        );

        await svc.SyncPromotionAsync(promo.Id, CancellationToken.None);
        promo.SyncStatus.Should().Be(PromoSyncStatus.NotSyncable);

        var syncedCount = await svc.ReconcileAllAsync(CancellationToken.None);
        syncedCount.Should().Be(0);
    }

    // ── 5. Public Picker Exclusion vs Platform Root Catalog ──────────────────

    /// <summary>
    /// Verifies that public edition providers exclude internal editions from customer-facing lists and category price floors even when flagged self-service.
    /// </summary>
    [Fact]
    public async Task PublicEditionProvider_ExcludesInternalEditionFromEditionsAndCategories_EvenWhenSelfServiceFlagged()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var db = CreateSqliteDb(conn);
        await db.Database.EnsureCreatedAsync();

        var catId = Guid.NewGuid();
        db.EditionCategories.Add(
            new EditionCategory
            {
                Id = catId,
                Name = "sports-academy",
                DisplayNameEn = "Sports Academy",
                IsSystem = true,
                SortOrder = 1,
            }
        );

        var internalEd = BuildInternalEdition();
        internalEd.EditionCategoryId = catId;
        internalEd.IsSelfServiceEnabled = true; // simulate accidental exposure
        internalEd.IsContactSalesOnly = true;

        var commercialEd = BuildCommercialEdition();
        commercialEd.EditionCategoryId = catId;
        db.Editions.AddRange(internalEd, commercialEd);
        db.EditionPrices.AddRange(
            new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = internalEd.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 1m,
            },
            new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = commercialEd.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 99m,
            }
        );
        await db.SaveChangesAsync();

        var provider = new PublicEditionProvider(
            new EditionRepository(db),
            new EditionCategoryRepository(db),
            Substitute.For<ICurrencyExchangeService>(),
            _enc
        );

        var publicEditions = await provider.GetPublicEditionsAsync(ct: CancellationToken.None);
        publicEditions.Select(e => e.Name).Should().BeEquivalentTo([commercialEd.DisplayNameEn!]);

        var publicCats = await provider.GetPublicCategoriesAsync(ct: CancellationToken.None);
        publicCats.Should().HaveCount(1);
        publicCats[0].FromPriceMonthly.Should().Be(99m);
    }

    /// <summary>
    /// Verifies that <c>GetEditions</c> and edition mappers expose <c>Scope</c>, project <c>IsFree = false</c> for internal editions, and hide internal editions from tenant callers.
    /// </summary>
    [Fact]
    public async Task GetEditions_And_EditionMappers_ExposeScope_AndHideInternalFromTenantContext()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var db = CreateSqliteDb(conn);
        await db.Database.EnsureCreatedAsync();

        var internalEd = BuildInternalEdition();
        internalEd.AllowLifetime = false;
        var commercialEd = BuildCommercialEdition();
        db.Editions.AddRange(internalEd, commercialEd);
        await db.SaveChangesAsync();

        var rootUser = Substitute.For<ICurrentUser>();
        rootUser.IsSystemProtectedAdmin.Returns(true);
        rootUser.ContextTenantId.Returns((Guid?)null);

        var rootHandler = new GetEditionsQueryHandler(
            new EditionRepository(db),
            new EditionListProjection(),
            rootUser,
            _enc
        );

        var rootCatalog = await rootHandler.Handle(
            new GetEditionsQuery(Page: 1, PageSize: 20),
            CancellationToken.None
        );
        rootCatalog.IsSuccess.Should().BeTrue();
        var internalItem = rootCatalog.Value.Items.Single(e =>
            e.Name == InternalTenantConstants.ScripeInternalEditionName
        );
        var commercialItem = rootCatalog.Value.Items.Single(e => e.Name == commercialEd.Name);
        internalItem.Scope.Should().Be("Internal");
        internalItem.IsFree.Should().BeFalse();
        commercialItem.Scope.Should().Be("Commercial");

        // Customer / tenant admin context MUST NOT see internal editions even if passed VisibleToTenantId
        var customerTenantId = Guid.NewGuid();
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.IsSystemProtectedAdmin.Returns(false);
        tenantUser.EffectiveTenantId.Returns(customerTenantId);

        var tenantCatalog = await new GetEditionsQueryHandler(
            new EditionRepository(db),
            new EditionListProjection(),
            tenantUser,
            _enc
        ).Handle(
            new GetEditionsQuery(Page: 1, PageSize: 20, VisibleToTenantId: customerTenantId),
            CancellationToken.None
        );
        tenantCatalog.IsSuccess.Should().BeTrue();
        tenantCatalog
            .Value.Items.Should()
            .NotContain(e => e.Name == InternalTenantConstants.ScripeInternalEditionName);

        // Compile-time response mappers also preserve Scope
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(ci => _enc.Encrypt(ci.Arg<Guid>()));
        var ids = new SecureIdMapper(codec);
        var mapper = Substitute.For<IMapper>();
        mapper.Map<List<EditionFeatureDto>>(Arg.Any<IEnumerable<EditionFeature>>()).Returns([]);
        internalEd.ToResponse(ids, mapper).Scope.Should().Be("Internal");
        commercialEd.ToResponse(ids, mapper).Scope.Should().Be("Commercial");
        internalEd.ToListResponse(ids).Scope.Should().Be("Internal");
        commercialEd.ToListResponse(ids).Scope.Should().Be("Commercial");
    }

    /// <summary>
    /// Verifies that fallback downgrade, pending signup checkout cancellation, and self-service assignment block internal tenants and internal editions.
    /// </summary>
    [Fact]
    public async Task FallbackDowngrade_CancelPendingCheckout_And_AssignEditionSelfService_BlockInternalTenantAndEdition()
    {
        var internalEdition = BuildInternalEdition();
        internalEdition.IsSelfServiceEnabled = true; // even if misconfigured
        var commercialEdition = BuildCommercialEdition();
        var internalSubId = Guid.NewGuid();
        var internalSub = new TenantSubscription
        {
            Id = internalSubId,
            TenantId = TestScripeTenantId,
            EditionId = internalEdition.Id,
            Edition = internalEdition,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.PendingPayment,
            StartDate = DateTime.UtcNow,
        };

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetByIdAsync(internalEdition.Id, Arg.Any<CancellationToken>())
            .Returns(internalEdition);
        editionRepo
            .GetByIdAsync(commercialEdition.Id, Arg.Any<CancellationToken>())
            .Returns(commercialEdition);

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetByIdAsync(internalSubId, Arg.Any<CancellationToken>()).Returns(internalSub);
        var uow = Substitute.For<IEntitlementsUnitOfWork>();

        var internalResolver = InternalResolver();

        // FallbackDowngradeService
        var fallback = new FallbackDowngradeService(
            subRepo,
            editionRepo,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IFeatureOverrideRepository>(),
            Substitute.For<IPublisher>(),
            NullLogger<FallbackDowngradeService>.Instance,
            tenantInfoResolver: internalResolver
        );
        var fallbackRes = await fallback.TryDowngradeToFallbackAsync(
            internalSub,
            TestScripeTenantId,
            RefundType.None,
            null,
            "test",
            CancellationToken.None
        );
        fallbackRes.IsFailure.Should().BeTrue();
        fallbackRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // CancelPendingSignupCheckout
        var cancelPendingRes = await new CancelPendingSignupCheckoutCommandHandler(
            subRepo,
            Substitute.For<IPaymentGatewayResolver>(),
            _enc,
            uow,
            NullLogger<CancelPendingSignupCheckoutCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        ).Handle(
            new CancelPendingSignupCheckoutCommand(_enc.Encrypt(internalSubId), null),
            CancellationToken.None
        );
        cancelPendingRes.IsFailure.Should().BeTrue();
        cancelPendingRes.Error.Type.Should().Be(ErrorType.Forbidden);

        // AssignEditionSelfService (internal edition AND internal tenant)
        var coreHandler = new AssignEditionCommandHandler(
            subRepo,
            editionRepo,
            _enc,
            uow,
            Substitute.For<IFeatureCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            Substitute.For<IEditionConstraintValidator>(),
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ICurrentUser>(),
            Substitute.For<ITenantResourceCountProvider>(),
            Substitute.For<ITrialSnapshotRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IEditionPromotionRepository>(),
            Substitute.For<ICurrencyExchangeService>(),
            Substitute.For<IEmailQueue>(),
            Substitute.For<ITenantAdminEmailResolver>(),
            Substitute.For<ITenantUrlResolver>(),
            NullLogger<AssignEditionCommandHandler>.Instance,
            tenantInfoResolver: InternalResolver()
        );
        var selfSvc = new AssignEditionSelfServiceCommandHandler(
            coreHandler,
            editionRepo,
            subRepo,
            Substitute.For<IEditionPriceRepository>(),
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<IPaymentGatewayResolver>(),
            _enc,
            uow,
            Options.Create(new SignupSettings()),
            Options.Create(new BrandingSettings()),
            NullLogger<AssignEditionSelfServiceCommandHandler>.Instance,
            tenantInfoResolver: internalResolver
        );

        var rSelf1 = await selfSvc.Handle(
            new AssignEditionSelfServiceCommand(
                _enc.Encrypt(Guid.NewGuid()),
                _enc.Encrypt(internalEdition.Id),
                CheckoutMode: "free"
            ),
            CancellationToken.None
        );
        rSelf1.IsFailure.Should().BeTrue();
        rSelf1.Error.Type.Should().Be(ErrorType.Forbidden);

        var rSelf2 = await selfSvc.Handle(
            new AssignEditionSelfServiceCommand(
                _enc.Encrypt(TestScripeTenantId),
                _enc.Encrypt(commercialEdition.Id),
                CheckoutMode: "free"
            ),
            CancellationToken.None
        );
        rSelf2.IsFailure.Should().BeTrue();
        rSelf2.Error.Type.Should().Be(ErrorType.Forbidden);

        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }
}
