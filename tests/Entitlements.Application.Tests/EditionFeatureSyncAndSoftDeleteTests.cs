using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Application.Services;
using Entitlements.Application.Tests.Quota;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Integration and unit regression coverage for soft-deleted <see cref="EditionFeature"/> upsert
/// roundtrips on real SQLite storage, unified 5-step <see cref="EffectiveFeatureMapBuilder"/> parity
/// with <see cref="FeatureChecker"/>, post-commit <see cref="SubscriptionChangedEvent"/> syncing,
/// explicit revocation statuses (<c>Canceled</c>/<c>Revoked</c>), and <c>AddOn</c> vs <c>Base</c> isolation.
/// </summary>
public sealed class EditionFeatureSyncAndSoftDeleteTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static IIdEncryptionService CreateEnc() =>
        new Core.Infrastructure.Services.IdEncryptionService(
            Options.Create(new Core.Infrastructure.Services.IdEncryptionOptions())
        );

    [Fact]
    public async Task SoftDeletedEditionFeature_SetRemovePublishDirectApplyRoundtrip_NeverThrowsDuplicateKeyOnSqlite()
    {
        await using var harness = new QuotaCounterTestHarness();
        var enc = CreateEnc();
        var editionId = Guid.NewGuid();
        var featureId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        await using (var seedCtx = harness.CreateContext(Guid.Empty))
        {
            seedCtx.Editions.Add(
                new Edition
                {
                    Id = editionId,
                    Name = "pro-roundtrip",
                    DisplayNameEn = "Pro",
                    Scope = EditionScope.Commercial,
                    AllowMonthly = true,
                }
            );
            seedCtx.Features.Add(
                new Feature
                {
                    Id = featureId,
                    Name = "Venue.Enabled",
                    Module = "Venue",
                    ValueType = FeatureValueType.Boolean,
                    DefaultValue = "false",
                }
            );
            seedCtx.TenantSubscriptions.Add(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EditionId = editionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Active,
                    StartDate = DateTime.UtcNow.AddDays(-1),
                    EndDate = DateTime.UtcNow.AddDays(29),
                    IsActive = true,
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        var publishedEvents = new List<SubscriptionChangedEvent>();
        var publisher = Substitute.For<IPublisher>();
        publisher
            .Publish(
                Arg.Any<DomainEventNotification<SubscriptionChangedEvent>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                publishedEvents.Add(
                    ci.Arg<DomainEventNotification<SubscriptionChangedEvent>>().Event
                );
                return Task.CompletedTask;
            });

        var featureCache = Substitute.For<IFeatureCache>();
        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);

        // 1. Add EditionFeature
        await using (var ctx1 = harness.CreateContext(Guid.Empty))
        {
            var res = await new SetEditionFeatureCommandHandler(
                new EditionRepository(ctx1),
                new FeatureRepository(ctx1),
                enc,
                new EntitlementsUnitOfWork(ctx1),
                featureCache,
                CreateLocalizer(),
                new SubscriptionRepository(ctx1),
                overrideRepo,
                publisher
            ).Handle(
                new SetEditionFeatureCommand(
                    enc.Encrypt(editionId),
                    enc.Encrypt(featureId),
                    "true"
                ),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        publishedEvents
            .Last()
            .EffectiveFeatures.Should()
            .ContainKey("Venue.Enabled")
            .WhoseValue.Should()
            .Be("true");
        publishedEvents.Last().EffectiveFeatures.Should().NotContainKey("CatalogPricing.Enabled");
        publishedEvents.Last().EffectiveFeatures.Should().NotContainKey("Finance.Enabled");

        // 2. Soft-delete EditionFeature via RemoveEditionFeatureCommandHandler
        await using (var ctx2 = harness.CreateContext(Guid.Empty))
        {
            var res = await new RemoveEditionFeatureCommandHandler(
                new EditionRepository(ctx2),
                new FeatureRepository(ctx2),
                enc,
                new EntitlementsUnitOfWork(ctx2),
                featureCache,
                CreateLocalizer(),
                new SubscriptionRepository(ctx2),
                overrideRepo,
                publisher
            ).Handle(
                new RemoveEditionFeatureCommand(enc.Encrypt(editionId), enc.Encrypt(featureId)),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        publishedEvents.Last().EffectiveFeatures["Venue.Enabled"].Should().Be("false");

        // 3. Re-enable the SAME (EditionId, FeatureId) via SetEditionFeature (must undelete cleanly, no duplicate index crash)
        await using (var ctx3 = harness.CreateContext(Guid.Empty))
        {
            var res = await new SetEditionFeatureCommandHandler(
                new EditionRepository(ctx3),
                new FeatureRepository(ctx3),
                enc,
                new EntitlementsUnitOfWork(ctx3),
                featureCache,
                CreateLocalizer(),
                new SubscriptionRepository(ctx3),
                overrideRepo,
                publisher
            ).Handle(
                new SetEditionFeatureCommand(
                    enc.Encrypt(editionId),
                    enc.Encrypt(featureId),
                    "true"
                ),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        await using (var verifyCtx = harness.CreateContext(Guid.Empty))
        {
            var rows = await verifyCtx
                .EditionFeatures.IgnoreQueryFilters()
                .Where(ef => ef.EditionId == editionId && ef.FeatureId == featureId)
                .ToListAsync();
            rows.Should().HaveCount(1);
            rows[0].IsDeleted.Should().BeFalse();
            rows[0].Value.Should().Be("true");
        }

        // 4. Soft-delete again, then re-enable via PublishEditionVersionCommandHandler (null ef.Feature nav resolution too)
        await using (var ctx4 = harness.CreateContext(Guid.Empty))
        {
            await new RemoveEditionFeatureCommandHandler(
                new EditionRepository(ctx4),
                new FeatureRepository(ctx4),
                enc,
                new EntitlementsUnitOfWork(ctx4),
                featureCache,
                CreateLocalizer()
            ).Handle(
                new RemoveEditionFeatureCommand(enc.Encrypt(editionId), enc.Encrypt(featureId)),
                CancellationToken.None
            );

            ctx4.EditionVersions.Add(
                new EditionVersion
                {
                    Id = versionId,
                    EditionId = editionId,
                    VersionNumber = 2,
                    Status = RolloutStatus.Draft,
                    FeatureValuesJson = $$"""{"{{featureId}}":"true"}""",
                }
            );
            await ctx4.SaveChangesAsync();
        }

        await using (var ctx5 = harness.CreateContext(Guid.Empty))
        {
            var currentUser = Substitute.For<ICurrentUser>();
            var pubRes = await new PublishEditionVersionCommandHandler(
                new EditionRepository(ctx5),
                new SubscriptionRepository(ctx5),
                Substitute.For<IEditionPriceRepository>(),
                enc,
                new EntitlementsUnitOfWork(ctx5),
                featureCache,
                publisher,
                CreateLocalizer(),
                currentUser,
                Substitute.For<ITenantHierarchyService>(),
                NullLogger<PublishEditionVersionCommandHandler>.Instance,
                new FeatureRepository(ctx5),
                overrideRepo
            ).Handle(
                new PublishEditionVersionCommand(
                    enc.Encrypt(editionId),
                    enc.Encrypt(versionId),
                    "Immediate",
                    null,
                    null
                ),
                CancellationToken.None
            );
            pubRes.IsSuccess.Should().BeTrue();
        }

        publishedEvents
            .Last()
            .EffectiveFeatures.Should()
            .ContainKey("Venue.Enabled")
            .WhoseValue.Should()
            .Be("true");

        // 5. Soft-delete once more, then re-enable via DirectApplyEditionFeaturesCommandHandler
        await using (var ctx6 = harness.CreateContext(Guid.Empty))
        {
            await new RemoveEditionFeatureCommandHandler(
                new EditionRepository(ctx6),
                new FeatureRepository(ctx6),
                enc,
                new EntitlementsUnitOfWork(ctx6),
                featureCache,
                CreateLocalizer()
            ).Handle(
                new RemoveEditionFeatureCommand(enc.Encrypt(editionId), enc.Encrypt(featureId)),
                CancellationToken.None
            );
        }

        await using (var ctx7 = harness.CreateContext(Guid.Empty))
        {
            var applyRes = await new DirectApplyEditionFeaturesCommandHandler(
                new EditionRepository(ctx7),
                new FeatureRepository(ctx7),
                new SubscriptionRepository(ctx7),
                enc,
                new EntitlementsUnitOfWork(ctx7),
                featureCache,
                publisher,
                CreateLocalizer(),
                Substitute.For<ICurrentUser>(),
                Substitute.For<ITenantHierarchyService>(),
                NullLogger<DirectApplyEditionFeaturesCommandHandler>.Instance,
                overrideRepo
            ).Handle(
                new DirectApplyEditionFeaturesCommand(
                    enc.Encrypt(editionId),
                    new Dictionary<string, string> { ["Venue.Enabled"] = "true" }
                ),
                CancellationToken.None
            );
            applyRes.IsSuccess.Should().BeTrue();
        }
    }

    [Fact]
    public async Task FeatureChecker_And_EffectiveFeatureMapBuilder_MatchAcrossPacksOverridesAndMarketingOnly()
    {
        var tenantId = Guid.NewGuid();
        var venueFeatureId = Guid.NewGuid();
        var financeFeatureId = Guid.NewGuid();
        var catalogFeatureId = Guid.NewGuid();
        var marketingFeatureId = Guid.NewGuid();

        var allFeatures = new List<Feature>
        {
            new()
            {
                Id = venueFeatureId,
                Name = "Venue.Enabled",
                Module = "Venue",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = financeFeatureId,
                Name = "Finance.Enabled",
                Module = "Finance",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = catalogFeatureId,
                Name = "CatalogPricing.Enabled",
                Module = "CatalogPricing",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = marketingFeatureId,
                Name = "Marketing.Badge",
                Module = "Platform",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
                IsMarketingOnly = true,
            },
        };

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "venue-plus",
            Features =
            [
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = venueFeatureId,
                    Feature = allFeatures[0],
                    Value = "true",
                    IsActive = true,
                },
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = marketingFeatureId,
                    Feature = allFeatures[3],
                    Value = "true",
                    IsActive = true,
                },
            ],
        };

        var baseSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var overrides = new List<TenantFeatureOverride>
        {
            // Explicit false override must override Venue pack expansion for Finance.Enabled
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FeatureId = financeFeatureId,
                Feature = allFeatures[1],
                Value = "false",
                IsDeleted = false,
            },
            // Even an override on IsMarketingOnly cannot enable it at runtime
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FeatureId = marketingFeatureId,
                Feature = allFeatures[3],
                Value = "true",
                IsDeleted = false,
            },
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([baseSub]);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo.GetWithFeaturesAsync(edition.Id, Arg.Any<CancellationToken>()).Returns(edition);

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(overrides);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns(allFeatures);
        featureRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(allFeatures);

        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memCache, NullLogger<FeatureCache>.Instance);
        var sp = new ServiceCollection()
            .AddScoped(_ => featureRepo)
            .AddScoped(_ => overrideRepo)
            .AddScoped(_ => subRepo)
            .BuildServiceProvider();
        var checker = new FeatureChecker(cache, sp, NullLogger<FeatureChecker>.Instance);

        var snapshot = await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
            tenantId,
            subRepo,
            editionRepo,
            overrideRepo,
            featureRepo
        );

        foreach (
            var flag in new[]
            {
                "Venue.Enabled",
                "CatalogPricing.Enabled",
                "Finance.Enabled",
                "Marketing.Badge",
            }
        )
        {
            var runtimeEnabled = await checker.IsEnabledAsync(tenantId, flag);
            var syncEnabled =
                snapshot.EffectiveFeatures.TryGetValue(flag, out var val)
                && val.Equals("true", StringComparison.OrdinalIgnoreCase);
            runtimeEnabled.Should().Be(syncEnabled, $"parity failed for '{flag}'");
        }

        snapshot.EffectiveFeatures["Venue.Enabled"].Should().Be("true");
        snapshot.EffectiveFeatures["CatalogPricing.Enabled"].Should().Be("false");
        snapshot.EffectiveFeatures["Finance.Enabled"].Should().Be("false");
        snapshot.EffectiveFeatures["Marketing.Badge"].Should().Be("false");
    }

    [Fact]
    public async Task CancelAndRevokeSubscription_EmitExplicitRevocationStatuses_AndProtectBaseWhenRevokingAddOn()
    {
        var enc = CreateEnc();
        var tenantId = Guid.NewGuid();
        var baseEditionId = Guid.NewGuid();
        var addOnEditionId = Guid.NewGuid();
        var crmFeatureId = Guid.NewGuid();
        var hrmsFeatureId = Guid.NewGuid();

        var crmFeature = new Feature
        {
            Id = crmFeatureId,
            Name = "CRM.Enabled",
            Module = "CRM",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };
        var hrmsFeature = new Feature
        {
            Id = hrmsFeatureId,
            Name = "HRMS.Enabled",
            Module = "Hrms",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };

        var baseEdition = new Edition
        {
            Id = baseEditionId,
            Name = "base-pro",
            Features =
            [
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = crmFeatureId,
                    Feature = crmFeature,
                    Value = "true",
                    IsActive = true,
                },
            ],
        };
        var baseSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = baseEditionId,
            Edition = baseEdition,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-10),
        };
        var addOnSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = addOnEditionId,
            Type = SubscriptionType.AddOn,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetWithFeaturesAsync(baseEditionId, Arg.Any<CancellationToken>())
            .Returns(baseEdition);

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([crmFeature, hrmsFeature]);

        var publishedChanged = new List<SubscriptionChangedEvent>();
        var publishedCanceled = new List<SubscriptionCanceledEvent>();
        var publisher = Substitute.For<IPublisher>();
        publisher
            .Publish(
                Arg.Any<DomainEventNotification<SubscriptionChangedEvent>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                publishedChanged.Add(
                    ci.Arg<DomainEventNotification<SubscriptionChangedEvent>>().Event
                );
                return Task.CompletedTask;
            });
        publisher
            .Publish(
                Arg.Any<DomainEventNotification<SubscriptionCanceledEvent>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                publishedCanceled.Add(
                    ci.Arg<DomainEventNotification<SubscriptionCanceledEvent>>().Event
                );
                return Task.CompletedTask;
            });

        // 1. Revoking an AddOn keeps Base active, skips override deletion & tenant cancellation
        subRepo.GetByIdAsync(addOnSub.Id, Arg.Any<CancellationToken>()).Returns(addOnSub);
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([baseSub]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);

        var revokeRes = await new RevokeSubscriptionCommandHandler(
            subRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            overrideRepo,
            currentUser,
            editionRepo,
            featureRepo: featureRepo
        ).Handle(new RevokeSubscriptionCommand(enc.Encrypt(addOnSub.Id)), CancellationToken.None);

        revokeRes.IsSuccess.Should().BeTrue();
        await overrideRepo
            .DidNotReceive()
            .SoftDeleteByTenantAsync(tenantId, Arg.Any<CancellationToken>());
        publishedCanceled.Should().BeEmpty();
        publishedChanged.Last().EditionId.Should().Be(baseEditionId);
        publishedChanged.Last().EditionName.Should().Be("base-pro");
        publishedChanged.Last().EffectiveFeatures["CRM.Enabled"].Should().Be("true");

        // 2. Revoking the Base subscription emits SubscriptionStatus == "Revoked" (IsRevocation == true)
        subRepo.GetByIdAsync(baseSub.Id, Arg.Any<CancellationToken>()).Returns(baseSub);
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);

        var baseRevokeRes = await new RevokeSubscriptionCommandHandler(
            subRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            overrideRepo,
            currentUser,
            editionRepo,
            featureRepo: featureRepo
        ).Handle(new RevokeSubscriptionCommand(enc.Encrypt(baseSub.Id)), CancellationToken.None);

        baseRevokeRes.IsSuccess.Should().BeTrue();
        publishedChanged.Last().SubscriptionStatus.Should().Be("Revoked");
        publishedChanged.Last().IsRevocation.Should().BeTrue();
        publishedCanceled.Should().HaveCount(1);

        // 3. CancelSubscription emits SubscriptionStatus == "Canceled" (IsRevocation == true)
        var cancelableSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = baseEditionId,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-10),
        };
        subRepo.GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>()).Returns(cancelableSub);
        subRepo.GetByIdAsync(cancelableSub.Id, Arg.Any<CancellationToken>()).Returns(cancelableSub);

        var cancelRes = await new CancelSubscriptionCommandHandler(
            subRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            NullLogger<CancelSubscriptionCommandHandler>.Instance,
            Substitute.For<IFallbackDowngradeService>(),
            Substitute.For<IEditionPromotionRepository>(),
            overrideRepo,
            editionRepo,
            featureRepo: featureRepo
        ).Handle(
            new CancelSubscriptionCommand(enc.Encrypt(tenantId), "requested", UseFallback: false),
            CancellationToken.None
        );

        cancelRes.IsSuccess.Should().BeTrue();
        publishedChanged.Last().SubscriptionStatus.Should().Be("Canceled");
        publishedChanged.Last().IsRevocation.Should().BeTrue();
    }

    [Fact]
    public async Task ResyncTenantPermissions_MergesAddOnVenuePackAndOverridesInUnifiedSnapshot()
    {
        var enc = CreateEnc();
        var tenantId = Guid.NewGuid();
        var baseEditionId = Guid.NewGuid();
        var addOnEditionId = Guid.NewGuid();

        var venueFeature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "Venue.Enabled",
            Module = "Venue",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };
        var crmFeature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "CRM.Enabled",
            Module = "CRM",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };
        var financeFeature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "Finance.Enabled",
            Module = "Finance",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };

        var baseEdition = new Edition
        {
            Id = baseEditionId,
            Name = "starter",
            Features =
            [
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = crmFeature.Id,
                    Feature = crmFeature,
                    Value = "true",
                    IsActive = true,
                },
            ],
        };
        var addOnEdition = new Edition
        {
            Id = addOnEditionId,
            Name = "venue-addon",
            Features =
            [
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = venueFeature.Id,
                    Feature = venueFeature,
                    Value = "true",
                    IsActive = true,
                },
            ],
        };

        var baseSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = baseEditionId,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-2),
        };
        var addOnSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = addOnEditionId,
            Type = SubscriptionType.AddOn,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-1),
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>()).Returns(baseSub);
        subRepo
            .GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([baseSub, addOnSub]);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo
            .GetWithFeaturesAsync(baseEditionId, Arg.Any<CancellationToken>())
            .Returns(baseEdition);
        editionRepo
            .GetWithFeaturesAsync(addOnEditionId, Arg.Any<CancellationToken>())
            .Returns(addOnEdition);

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = financeFeature.Id,
                    Feature = financeFeature,
                    Value = "false",
                },
            ]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([venueFeature, crmFeature, financeFeature]);

        SubscriptionChangedEvent? captured = null;
        var publisher = Substitute.For<IPublisher>();
        publisher
            .Publish(
                Arg.Any<DomainEventNotification<SubscriptionChangedEvent>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                captured = ci.Arg<DomainEventNotification<SubscriptionChangedEvent>>().Event;
                return Task.CompletedTask;
            });

        var res = await new ResyncTenantPermissionsCommandHandler(
            subRepo,
            editionRepo,
            enc,
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            Substitute.For<ICurrentUser>(),
            NullLogger<ResyncTenantPermissionsCommandHandler>.Instance,
            overrideRepo,
            featureRepo: featureRepo
        ).Handle(new ResyncTenantPermissionsCommand(enc.Encrypt(tenantId)), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.EditionId.Should().Be(baseEditionId);
        captured.EditionName.Should().Be("starter");
        captured.EffectiveFeatures["CRM.Enabled"].Should().Be("true");
        captured.EffectiveFeatures["Venue.Enabled"].Should().Be("true");
        captured.EffectiveFeatures.Should().NotContainKey("CatalogPricing.Enabled");
        captured.EffectiveFeatures["Finance.Enabled"].Should().Be("false");
    }

    [Fact]
    public async Task EffectiveFeatureMapBuilder_And_FeatureChecker_DoNotEnableCatalogPricingOrFinance_WhenOnlyVenueIsEnabled()
    {
        var tenantId = Guid.NewGuid();
        var allFeatures = new List<Feature>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Venue.Enabled",
                Module = "Venue",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "CatalogPricing.Enabled",
                Module = "CatalogPricing",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "CatalogPricing.DynamicRules.Enabled",
                Module = "CatalogPricing",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "CatalogPricing.TaxesDiscounts.Enabled",
                Module = "CatalogPricing",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Finance.Enabled",
                Module = "Finance",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Finance.OnlineGateways.Enabled",
                Module = "Finance",
                ValueType = FeatureValueType.Boolean,
                DefaultValue = "false",
            },
        };

        var venueFeature = allFeatures[0];
        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "venue-only-edition",
            Features =
            [
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = venueFeature.Id,
                    Feature = venueFeature,
                    Value = "true",
                    IsActive = true,
                },
            ],
        };

        var directMap = EffectiveFeatureMapBuilder.Build(edition, allFeatures: allFeatures);
        directMap["Venue.Enabled"].Should().Be("true");
        directMap["CatalogPricing.Enabled"].Should().Be("false");
        directMap["CatalogPricing.DynamicRules.Enabled"].Should().Be("false");
        directMap["CatalogPricing.TaxesDiscounts.Enabled"].Should().Be("false");
        directMap["Finance.Enabled"].Should().Be("false");
        directMap["Finance.OnlineGateways.Enabled"].Should().Be("false");

        var baseSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Type = SubscriptionType.Monthly,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow.AddDays(-1),
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([baseSub]);
        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo.GetWithFeaturesAsync(edition.Id, Arg.Any<CancellationToken>()).Returns(edition);
        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([]);
        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns(allFeatures);
        featureRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(allFeatures);

        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memCache, NullLogger<FeatureCache>.Instance);
        var sp = new ServiceCollection()
            .AddScoped(_ => featureRepo)
            .AddScoped(_ => overrideRepo)
            .AddScoped(_ => subRepo)
            .BuildServiceProvider();
        var checker = new FeatureChecker(cache, sp, NullLogger<FeatureChecker>.Instance);

        var snapshot = await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
            tenantId,
            subRepo,
            editionRepo,
            overrideRepo,
            featureRepo
        );

        snapshot.EffectiveFeatures["Venue.Enabled"].Should().Be("true");
        foreach (
            var commercialFlag in new[]
            {
                "CatalogPricing.Enabled",
                "CatalogPricing.DynamicRules.Enabled",
                "CatalogPricing.TaxesDiscounts.Enabled",
                "Finance.Enabled",
                "Finance.OnlineGateways.Enabled",
            }
        )
        {
            snapshot.EffectiveFeatures[commercialFlag].Should().Be("false");
            (await checker.IsEnabledAsync(tenantId, commercialFlag)).Should().BeFalse();
        }
        (await checker.IsEnabledAsync(tenantId, "Venue.Enabled")).Should().BeTrue();
    }
}
