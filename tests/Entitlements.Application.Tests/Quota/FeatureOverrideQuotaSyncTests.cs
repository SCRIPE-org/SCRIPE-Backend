using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;
using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Persistence.Seeding;
using Entitlements.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// Milestone 9 tests verifying:
/// 1. QuotaFeatureMap includes Integrations.ApiKeys.MaxPerTenant -> api_key.
/// 2. SetFeatureOverrideCommandHandler &amp; RemoveFeatureOverrideCommandHandler sync Numeric QuotaCounters (Edition + Overrides).
/// 3. ResyncTenantPermissionsCommandHandler preserves active non-deleted overrides.
/// 4. EntitlementsDevDataSeeder is idempotent, seeds Ahly overrides, and syncs dev QuotaCounters without clobbering Used/Reserved.
/// </summary>
public sealed class FeatureOverrideQuotaSyncTests
{
    private static IIdEncryptionService CreateEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.ArgAt<string>(0);
                if (
                    raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw[4..], "N", out var g)
                )
                {
                    return (Guid?)g;
                }

                return Guid.TryParse(raw, out var parsed) ? (Guid?)parsed : null;
            });
        return enc;
    }

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.NotFound(Arg.Any<string>()).Returns(ci => $"not_found:{ci.Arg<string>()}");
        return l;
    }

    private static Feature MakeFeature(
        Guid id,
        string name,
        FeatureValueType valueType,
        string defaultValue,
        string module = "Integrations"
    ) =>
        new()
        {
            Id = id,
            Name = name,
            DisplayNameEn = name,
            ValueType = valueType,
            DefaultValue = defaultValue,
            Module = module,
            IsDeleted = false,
        };

    private static Edition MakeEdition(
        string name,
        params (Feature Feature, string Value)[] features
    )
    {
        var editionId = Guid.NewGuid();
        var edition = new Edition
        {
            Id = editionId,
            Name = name,
            DisplayNameEn = name,
            IsSystem = true,
            IsRetired = false,
            Features = new List<EditionFeature>(),
        };

        foreach (var (feature, value) in features)
        {
            edition.Features.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    FeatureId = feature.Id,
                    Value = value,
                    Feature = feature,
                    Edition = edition,
                }
            );
        }

        return edition;
    }

    /// <summary>
    /// Ensures QuotaCounterProvisioner.QuotaFeatureMap maps Integrations.ApiKeys.MaxPerTenant to QuotaResourceTypes.ApiKey ("api_key").
    /// </summary>
    [Fact]
    public void QuotaFeatureMap_ShouldMapIntegrationsApiKeysLimitToApiKeyResourceType()
    {
        QuotaResourceTypes.ApiKey.Should().Be("api_key");
        QuotaCounterProvisioner
            .QuotaFeatureMap.Should()
            .ContainKey("Integrations.ApiKeys.MaxPerTenant");
        QuotaCounterProvisioner
            .QuotaFeatureMap["Integrations.ApiKeys.MaxPerTenant"]
            .Should()
            .Be("api_key");
    }

    /// <summary>
    /// Verifies creating a Numeric feature override merges Edition features + active overrides
    /// and re-provisions QuotaCounter limits with the applied override value.
    /// </summary>
    [Fact]
    public async Task SetFeatureOverride_NumericFeature_Create_SyncsMergedEditionPlusOverrideQuotaCounters()
    {
        var tenantId = Guid.NewGuid();
        var parentTenantId = Guid.NewGuid();
        var apiKeyFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var adminsFeature = MakeFeature(
            Guid.NewGuid(),
            "Identity.Admins.MaxPerTenant",
            FeatureValueType.Numeric,
            "1",
            "Identity"
        );
        var venueFeature = MakeFeature(
            Guid.NewGuid(),
            "Venue.MaxResources",
            FeatureValueType.Numeric,
            "1",
            "Venue"
        );

        var edition = MakeEdition(
            "sports-enterprise",
            (apiKeyFeature, "5"),
            (adminsFeature, "25"),
            (venueFeature, "10")
        );

        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Status = SubscriptionStatus.Active,
            Type = SubscriptionType.Yearly,
            StartDate = DateTime.UtcNow.AddDays(-10),
        };

        var existingVenueOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = venueFeature.Id,
            Feature = venueFeature,
            Value = "50",
            IsActive = true,
            IsDeleted = false,
        };

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAndFeatureAsync(
                tenantId,
                apiKeyFeature.Id,
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns((TenantFeatureOverride?)null);
        overrideRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([existingVenueOverride]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetByIdAsync(apiKeyFeature.Id, Arg.Any<CancellationToken>())
            .Returns(apiKeyFeature);

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([sub]);

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .GetParentTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(parentTenantId);

        var provisioner = Substitute.For<IQuotaCounterProvisioner>();
        var enc = CreateEncryption();

        var handler = new SetFeatureOverrideCommandHandler(
            overrideRepo,
            featureRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            subRepo,
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<ISender>(),
            provisioner,
            hierarchy
        );

        var result = await handler.Handle(
            new SetFeatureOverrideCommand(
                enc.Encrypt(tenantId),
                enc.Encrypt(apiKeyFeature.Id),
                "10",
                "Dev PAT limit increase"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await provisioner
            .Received(1)
            .ProvisionAsync(
                tenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Integrations.ApiKeys.MaxPerTenant"] == "10"
                    && d["Venue.MaxResources"] == "50"
                    && d["Identity.Admins.MaxPerTenant"] == "25"
                ),
                parentTenantId,
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies updating an existing Numeric override pushes the new limit to IQuotaCounterProvisioner.
    /// </summary>
    [Fact]
    public async Task SetFeatureOverride_NumericFeature_Update_SyncsUpdatedLimitToQuotaCounterProvisioner()
    {
        var tenantId = Guid.NewGuid();
        var apiKeyFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var adminsFeature = MakeFeature(
            Guid.NewGuid(),
            "Identity.Admins.MaxPerTenant",
            FeatureValueType.Numeric,
            "1",
            "Identity"
        );

        var edition = MakeEdition("sports-enterprise", (apiKeyFeature, "5"), (adminsFeature, "25"));
        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Status = SubscriptionStatus.Active,
            Type = SubscriptionType.Yearly,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var existing = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = apiKeyFeature.Id,
            Feature = apiKeyFeature,
            Value = "10",
            IsActive = true,
            IsDeleted = false,
        };

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAndFeatureAsync(
                tenantId,
                apiKeyFeature.Id,
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(existing);
        overrideRepo
            .GetTrackedByIdAsync(existing.Id, true, Arg.Any<CancellationToken>())
            .Returns(existing);
        overrideRepo.GetByTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([existing]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetByIdAsync(apiKeyFeature.Id, Arg.Any<CancellationToken>())
            .Returns(apiKeyFeature);

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([sub]);

        var provisioner = Substitute.For<IQuotaCounterProvisioner>();
        var enc = CreateEncryption();

        var handler = new SetFeatureOverrideCommandHandler(
            overrideRepo,
            featureRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            subRepo,
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<ISender>(),
            provisioner
        );

        var result = await handler.Handle(
            new SetFeatureOverrideCommand(
                enc.Encrypt(tenantId),
                enc.Encrypt(apiKeyFeature.Id),
                "25",
                "Expanded enterprise PAT cap"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existing.Value.Should().Be("25");
        await provisioner
            .Received(1)
            .ProvisionAsync(
                tenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Integrations.ApiKeys.MaxPerTenant"] == "25"
                    && d["Identity.Admins.MaxPerTenant"] == "25"
                ),
                null,
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies removing a Numeric override reverts that resource's quota limit back to Edition default
    /// while preserving unrelated active overrides.
    /// </summary>
    [Fact]
    public async Task RemoveFeatureOverride_NumericFeature_RevertsQuotaCounterToEditionLimitAndPreservesOtherOverrides()
    {
        var tenantId = Guid.NewGuid();
        var apiKeyFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var venueFeature = MakeFeature(
            Guid.NewGuid(),
            "Venue.MaxResources",
            FeatureValueType.Numeric,
            "1",
            "Venue"
        );

        var edition = MakeEdition("sports-enterprise", (apiKeyFeature, "5"), (venueFeature, "10"));
        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Status = SubscriptionStatus.Active,
            Type = SubscriptionType.Yearly,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var apiKeyOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = apiKeyFeature.Id,
            Feature = apiKeyFeature,
            Value = "10",
            IsActive = true,
            IsDeleted = false,
        };
        var venueOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = venueFeature.Id,
            Feature = venueFeature,
            Value = "50",
            IsActive = true,
            IsDeleted = false,
        };

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAndFeatureAsync(
                tenantId,
                apiKeyFeature.Id,
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns(apiKeyOverride);
        overrideRepo
            .GetTrackedByIdAsync(apiKeyOverride.Id, false, Arg.Any<CancellationToken>())
            .Returns(apiKeyOverride);
        overrideRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([apiKeyOverride, venueOverride]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetByIdAsync(apiKeyFeature.Id, Arg.Any<CancellationToken>())
            .Returns(apiKeyFeature);

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([sub]);

        var provisioner = Substitute.For<IQuotaCounterProvisioner>();
        var enc = CreateEncryption();

        var handler = new RemoveFeatureOverrideCommandHandler(
            overrideRepo,
            featureRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            subRepo,
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<ISender>(),
            provisioner
        );

        var result = await handler.Handle(
            new RemoveFeatureOverrideCommand(enc.Encrypt(tenantId), enc.Encrypt(apiKeyFeature.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        apiKeyOverride.IsDeleted.Should().BeTrue();
        await provisioner
            .Received(1)
            .ProvisionAsync(
                tenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Integrations.ApiKeys.MaxPerTenant"] == "5" && d["Venue.MaxResources"] == "50"
                ),
                null,
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies removing a Numeric override when the edition omits that feature reverts it to Feature.DefaultValue.
    /// </summary>
    [Fact]
    public async Task RemoveFeatureOverride_NumericFeatureNotInEdition_RevertsToFeatureDefaultValue()
    {
        var tenantId = Guid.NewGuid();
        var apiKeyFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var adminsFeature = MakeFeature(
            Guid.NewGuid(),
            "Identity.Admins.MaxPerTenant",
            FeatureValueType.Numeric,
            "1",
            "Identity"
        );

        var edition = MakeEdition("sports-starter", (adminsFeature, "3"));
        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Edition = edition,
            Status = SubscriptionStatus.Active,
            Type = SubscriptionType.Free,
            StartDate = DateTime.UtcNow.AddDays(-5),
        };

        var apiKeyOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = apiKeyFeature.Id,
            Feature = apiKeyFeature,
            Value = "10",
            IsActive = true,
            IsDeleted = false,
        };

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAndFeatureAsync(
                tenantId,
                apiKeyFeature.Id,
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns(apiKeyOverride);
        overrideRepo
            .GetTrackedByIdAsync(apiKeyOverride.Id, false, Arg.Any<CancellationToken>())
            .Returns(apiKeyOverride);
        overrideRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([apiKeyOverride]);

        var featureRepo = Substitute.For<IFeatureRepository>();
        featureRepo
            .GetByIdAsync(apiKeyFeature.Id, Arg.Any<CancellationToken>())
            .Returns(apiKeyFeature);

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns([sub]);

        var provisioner = Substitute.For<IQuotaCounterProvisioner>();
        var enc = CreateEncryption();

        var handler = new RemoveFeatureOverrideCommandHandler(
            overrideRepo,
            featureRepo,
            enc,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<IFeatureCache>(),
            CreateLocalizer(),
            subRepo,
            Substitute.For<ISubscriptionPricingService>(),
            Substitute.For<ISender>(),
            provisioner
        );

        var result = await handler.Handle(
            new RemoveFeatureOverrideCommand(enc.Encrypt(tenantId), enc.Encrypt(apiKeyFeature.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await provisioner
            .Received(1)
            .ProvisionAsync(
                tenantId,
                Arg.Is<Dictionary<string, string>>(d =>
                    d["Integrations.ApiKeys.MaxPerTenant"] == "0"
                    && d["Identity.Admins.MaxPerTenant"] == "3"
                ),
                null,
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies ResyncTenantPermissionsCommandHandler preserves active non-deleted TenantFeatureOverrides
    /// in the published SubscriptionChangedEvent while ignoring inactive and soft-deleted overrides.
    /// </summary>
    [Fact]
    public async Task ResyncTenantPermissions_PreservesActiveNonDeletedOverridesInPublishedEvent()
    {
        var tenantId = Guid.NewGuid();
        var apiKeyFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var delegationFeature = MakeFeature(
            Guid.NewGuid(),
            "Identity.VacationDelegation",
            FeatureValueType.Boolean,
            "false",
            "Identity"
        );
        var venueFeature = MakeFeature(
            Guid.NewGuid(),
            "Venue.MaxResources",
            FeatureValueType.Numeric,
            "1",
            "Venue"
        );

        var edition = MakeEdition(
            "sports-enterprise",
            (apiKeyFeature, "5"),
            (delegationFeature, "false"),
            (venueFeature, "10")
        );

        var sub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = edition.Id,
            Status = SubscriptionStatus.Active,
            Type = SubscriptionType.Yearly,
            StartDate = DateTime.UtcNow.AddDays(-20),
        };

        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo.GetActiveBaseAsync(tenantId, Arg.Any<CancellationToken>()).Returns(sub);

        var editionRepo = Substitute.For<IEditionRepository>();
        editionRepo.GetWithFeaturesAsync(edition.Id, Arg.Any<CancellationToken>()).Returns(edition);

        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = apiKeyFeature.Id,
                    Feature = apiKeyFeature,
                    Value = "10",
                    IsActive = true,
                    IsDeleted = false,
                },
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = delegationFeature.Id,
                    Feature = delegationFeature,
                    Value = "true",
                    IsActive = true,
                    IsDeleted = false,
                },
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = venueFeature.Id,
                    Feature = venueFeature,
                    Value = "99",
                    IsActive = false,
                    IsDeleted = false,
                },
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = venueFeature.Id,
                    Feature = venueFeature,
                    Value = "77",
                    IsActive = true,
                    IsDeleted = true,
                },
            ]);

        DomainEventNotification<SubscriptionChangedEvent>? published = null;
        var publisher = Substitute.For<IPublisher>();
        publisher
            .When(p =>
                p.Publish(
                    Arg.Any<DomainEventNotification<SubscriptionChangedEvent>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => published = ci.Arg<DomainEventNotification<SubscriptionChangedEvent>>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        var enc = CreateEncryption();

        var handler = new ResyncTenantPermissionsCommandHandler(
            subRepo,
            editionRepo,
            enc,
            Substitute.For<IFeatureCache>(),
            publisher,
            CreateLocalizer(),
            currentUser,
            NullLogger<ResyncTenantPermissionsCommandHandler>.Instance,
            overrideRepo
        );

        var result = await handler.Handle(
            new ResyncTenantPermissionsCommand(enc.Encrypt(tenantId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        published.Should().NotBeNull();
        published!.Event.EffectiveFeatures["Integrations.ApiKeys.MaxPerTenant"].Should().Be("10");
        published.Event.EffectiveFeatures["Identity.VacationDelegation"].Should().Be("true");
        published.Event.EffectiveFeatures["Venue.MaxResources"].Should().Be("10");
    }

    /// <summary>
    /// Verifies EntitlementsDevDataSeeder runs idempotently twice on a real SQLite schema,
    /// excludes retired editions, seeds Ahly PAT + Venue overrides, and provisions dev QuotaCounters
    /// without clobbering existing Used or Reserved counters.
    /// </summary>
    [Fact]
    public async Task EntitlementsDevDataSeeder_SeedDevAsync_IsIdempotentAndSyncsQuotaCountersWithoutClobberingUsed()
    {
        await using var harness = new QuotaCounterTestHarness();

        var apiKeysFeature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var venueResourceFeature = MakeFeature(
            Guid.NewGuid(),
            "Venue.MaxResources",
            FeatureValueType.Numeric,
            "1",
            "Venue"
        );
        var adminsFeature = MakeFeature(
            Guid.NewGuid(),
            "Identity.Admins.MaxPerTenant",
            FeatureValueType.Numeric,
            "1",
            "Identity"
        );

        var retiredPro = MakeEdition("pro", (apiKeysFeature, "99"), (adminsFeature, "99"));
        retiredPro.IsRetired = true;

        var sportsStarter = MakeEdition(
            "sports-starter",
            (apiKeysFeature, "0"),
            (venueResourceFeature, "1"),
            (adminsFeature, "1")
        );
        var sportsPro = MakeEdition(
            "sports-pro",
            (apiKeysFeature, "2"),
            (venueResourceFeature, "5"),
            (adminsFeature, "10")
        );
        var sportsEnterprise = MakeEdition(
            "sports-enterprise",
            (apiKeysFeature, "5"),
            (venueResourceFeature, "10"),
            (adminsFeature, "25")
        );
        var sportsUltra = MakeEdition(
            "sports-ultra",
            (apiKeysFeature, "-1"),
            (venueResourceFeature, "-1"),
            (adminsFeature, "-1")
        );

        await using (var seedCtx = harness.CreateContext(Guid.Empty))
        {
            await seedCtx.Features.AddRangeAsync(
                apiKeysFeature,
                venueResourceFeature,
                adminsFeature
            );
            await seedCtx.Editions.AddRangeAsync(
                retiredPro,
                sportsStarter,
                sportsPro,
                sportsEnterprise,
                sportsUltra
            );
            await seedCtx.SaveChangesAsync();
        }

        await harness.SeedCounterAsync(
            DevSeedConstants.AhlyTenantId,
            QuotaResourceTypes.ApiKey,
            used: 3,
            reserved: 1,
            max: 1
        );

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddScoped(_ => harness.CreateContext(Guid.Empty));
        services.AddScoped<IQuotaCounterRepository>(sp =>
            harness.CreateRepository(sp.GetRequiredService<EntitlementsDbContext>())
        );
        services.AddSingleton<IQuotaCounterProvisioner>(sp => new QuotaCounterProvisioner(
            sp,
            NullLogger<QuotaCounterProvisioner>.Instance
        ));
        await using var sp = services.BuildServiceProvider();

        var seeder = new EntitlementsDevDataSeeder();
        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = harness.CreateContext(Guid.Empty);

        var subs = await verifyCtx
            .TenantSubscriptions.IgnoreQueryFilters()
            .Where(s => DevSeedConstants.AllTenantIds.Contains(s.TenantId) && !s.IsDeleted)
            .ToListAsync();
        subs.Should().HaveCount(DevSeedConstants.AllTenantIds.Count);
        subs.Single(s => s.TenantId == DevSeedConstants.AhlyTenantId)
            .EditionId.Should()
            .Be(sportsEnterprise.Id);
        subs.Single(s => s.TenantId == DevSeedConstants.ArabContractorsTenantId)
            .EditionId.Should()
            .Be(sportsEnterprise.Id);
        subs.Single(s => s.TenantId == DevSeedConstants.CityTenantId)
            .EditionId.Should()
            .Be(sportsPro.Id);
        subs.Single(s => s.TenantId == DevSeedConstants.FalconTenantId)
            .EditionId.Should()
            .Be(sportsUltra.Id);
        subs.Single(s => s.TenantId == DevSeedConstants.CommunityTenantId)
            .EditionId.Should()
            .Be(sportsStarter.Id);

        var ahlyOverrides = await verifyCtx
            .TenantFeatureOverrides.IgnoreQueryFilters()
            .Where(o => o.TenantId == DevSeedConstants.AhlyTenantId && !o.IsDeleted && o.IsActive)
            .ToListAsync();
        ahlyOverrides.Should().HaveCount(2);
        ahlyOverrides.Single(o => o.FeatureId == venueResourceFeature.Id).Value.Should().Be("50");
        ahlyOverrides.Single(o => o.FeatureId == apiKeysFeature.Id).Value.Should().Be("10");

        var ahlyApiKeyCounter = await harness.ReadAsync(
            DevSeedConstants.AhlyTenantId,
            QuotaResourceTypes.ApiKey
        );
        ahlyApiKeyCounter.Should().NotBeNull();
        ahlyApiKeyCounter!.Max.Should().Be(10);
        ahlyApiKeyCounter.Used.Should().Be(3);
        ahlyApiKeyCounter.Reserved.Should().Be(1);

        var ahlyAdminCounter = await harness.ReadAsync(
            DevSeedConstants.AhlyTenantId,
            QuotaResourceTypes.Admin
        );
        ahlyAdminCounter.Should().NotBeNull();
        ahlyAdminCounter!.Max.Should().Be(25);

        var cityApiKeyCounter = await harness.ReadAsync(
            DevSeedConstants.CityTenantId,
            QuotaResourceTypes.ApiKey
        );
        cityApiKeyCounter.Should().NotBeNull();
        cityApiKeyCounter!.Max.Should().Be(2);

        var falconApiKeyCounter = await harness.ReadAsync(
            DevSeedConstants.FalconTenantId,
            QuotaResourceTypes.ApiKey
        );
        falconApiKeyCounter.Should().NotBeNull();
        falconApiKeyCounter!.Max.Should().Be(-1);

        var communityApiKeyCounter = await harness.ReadAsync(
            DevSeedConstants.CommunityTenantId,
            QuotaResourceTypes.ApiKey
        );
        communityApiKeyCounter.Should().NotBeNull();
        communityApiKeyCounter!.Max.Should().Be(0);

        var duplicateCheck = await verifyCtx
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.TenantId == DevSeedConstants.AhlyTenantId
                && q.ResourceType == QuotaResourceTypes.ApiKey
                && !q.IsDeleted
            )
            .CountAsync();
        duplicateCheck.Should().Be(1);
    }

    /// <summary>
    /// Regression check for #107 Bug 2: verifies <see cref="FeatureOverrideRepository"/> with
    /// <c>includeDeleted: true</c> bypasses global soft-delete and tenant filters so Set -> Remove -> Set
    /// undeletes and updates the existing row instead of colliding on the (TenantId, FeatureId) unique index.
    /// </summary>
    [Fact]
    public async Task FeatureOverrideRepository_SetRemoveSet_ShouldFindAndUndeleteSoftDeletedRowWithoutUniqueIndexViolation()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var feature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );

        await using (var seedCtx = harness.CreateContext(Guid.Empty))
        {
            await seedCtx.Features.AddAsync(feature);
            await seedCtx.SaveChangesAsync();
        }

        await using (var createCtx = harness.CreateContext(tenantId))
        {
            var repo = new FeatureOverrideRepository(createCtx);
            await repo.AddAsync(
                new TenantFeatureOverride
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FeatureId = feature.Id,
                    Value = "2",
                    Reason = "Tight quota",
                    IsActive = true,
                }
            );
            await createCtx.SaveChangesAsync();
        }

        await using (var deleteCtx = harness.CreateContext(Guid.Empty))
        {
            var repo = new FeatureOverrideRepository(deleteCtx);
            var active = await repo.GetByTenantAndFeatureAsync(
                tenantId,
                feature.Id,
                includeDeleted: false
            );
            active.Should().NotBeNull();
            var tracked = await repo.GetTrackedByIdAsync(active!.Id, includeDeleted: false);
            tracked.Should().NotBeNull();
            tracked!.IsDeleted = true;
            tracked.DeletedAt = DateTime.UtcNow;
            await deleteCtx.SaveChangesAsync();
        }

        await using (var restoreCtx = harness.CreateContext(Guid.Empty))
        {
            var repo = new FeatureOverrideRepository(restoreCtx);
            var existingDeleted = await repo.GetByTenantAndFeatureAsync(
                tenantId,
                feature.Id,
                includeDeleted: true
            );
            existingDeleted.Should().NotBeNull();
            existingDeleted!.IsDeleted.Should().BeTrue();

            var tracked = await repo.GetTrackedByIdAsync(existingDeleted.Id, includeDeleted: true);
            tracked.Should().NotBeNull();
            tracked!.IsDeleted = false;
            tracked.DeletedAt = null;
            tracked.IsActive = true;
            tracked.Value = "5";
            await restoreCtx.SaveChangesAsync();
        }

        await using var verifyCtx = harness.CreateContext(Guid.Empty);
        var verifyRepo = new FeatureOverrideRepository(verifyCtx);
        var byTenant = await verifyRepo.GetByTenantAsync(tenantId);
        byTenant.Should().HaveCount(1);
        byTenant[0].Value.Should().Be("5");

        var activeAfterRestore = await verifyRepo.GetByTenantAndFeatureAsync(
            tenantId,
            feature.Id,
            includeDeleted: false
        );
        activeAfterRestore.Should().NotBeNull();
        activeAfterRestore!.Value.Should().Be("5");

        var softDeletedCount = await verifyRepo.SoftDeleteByTenantAndFeaturesAsync(
            tenantId,
            new HashSet<Guid> { feature.Id }
        );
        softDeletedCount.Should().Be(1);
        await verifyCtx.SaveChangesAsync();

        (await verifyRepo.GetByTenantAsync(tenantId)).Should().BeEmpty();
    }

    /// <summary>
    /// Regression check for #107 Bug 3: verifies <see cref="CachingBehavior{TRequest,TResponse}"/>
    /// triggers <see cref="ITenantFeatureCacheInvalidator.InvalidateAll"/> post-commit for commands
    /// declaring the <c>Features:</c> prefix, clearing any stale pre-commit cached values.
    /// </summary>
    [Fact]
    public async Task CachingBehavior_ShouldInvalidateFeatureCachePostCommit_ForFeatureCommands()
    {
        var tenantId = Guid.NewGuid();
        var cache = new FeatureCache(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<FeatureCache>.Instance
        );
        cache.Set(
            tenantId,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Integrations.ApiKeys.MaxPerTenant"] = "2",
            }
        );

        var services = new ServiceCollection();
        services.AddSingleton<ITenantFeatureCacheInvalidator>(cache);
        await using var sp = services.BuildServiceProvider();

        var behavior = new CachingBehavior<RemoveFeatureOverrideCommand, Result>(
            Substitute.For<ICacheService>(),
            Substitute.For<ICurrentUser>(),
            NullLogger<CachingBehavior<RemoveFeatureOverrideCommand, Result>>.Instance,
            sp
        );

        var result = await behavior.Handle(
            new RemoveFeatureOverrideCommand("enc_tenant", "enc_feature"),
            () =>
            {
                // Simulate a concurrent/post-handler read populating FeatureCache BEFORE commit.
                cache.Set(
                    tenantId,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Integrations.ApiKeys.MaxPerTenant"] = "2",
                    }
                );
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        cache.Get(tenantId).Should().BeNull();
    }

    /// <summary>
    /// Regression check for #111: verifies <see cref="FeatureOverrideRepository"/> and
    /// <see cref="OverrideCostRepository"/> execute explicit tenantId-parameterized reads and
    /// soft-deletes cleanly when <see cref="ICurrentUser.TenantId"/> is <c>null</c> (PlatformAdmin / Hangfire).
    /// </summary>
    [Fact]
    public async Task PlatformAdminNullTenantContext_ShouldReadAndSoftDeleteOverridesAndCostsAcrossTenants()
    {
        var connStr = $"Data Source=file:plat-ovr-{Guid.NewGuid():N}?mode=memory&cache=shared";
        await using var keepAlive = new SqliteConnection(connStr);
        await keepAlive.OpenAsync();

        static PostgreSqlEntitlementsDbContext CreateNullTenantCtx(string cs)
        {
            var opts = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
                .UseSqlite(cs)
                .Options;
            var platformUser = Substitute.For<ICurrentUser>();
            platformUser.TenantId.Returns((Guid?)null);
            platformUser.EffectiveTenantId.Returns((Guid?)null);
            return new PostgreSqlEntitlementsDbContext(
                opts,
                new DatabaseOptions { Provider = "PostgreSql" },
                platformUser
            );
        }

        await using (var schemaCtx = CreateNullTenantCtx(connStr))
            await schemaCtx.Database.EnsureCreatedAsync();

        var tenantId = Guid.NewGuid();
        var feature = MakeFeature(
            Guid.NewGuid(),
            "Integrations.ApiKeys.MaxPerTenant",
            FeatureValueType.Numeric,
            "0"
        );
        var overrideId = Guid.NewGuid();

        await using (var seedCtx = CreateNullTenantCtx(connStr))
        {
            await seedCtx.Features.AddAsync(feature);
            await seedCtx.TenantFeatureOverrides.AddAsync(
                new TenantFeatureOverride
                {
                    Id = overrideId,
                    TenantId = tenantId,
                    FeatureId = feature.Id,
                    Value = "10",
                    Reason = "Platform override",
                    IsActive = true,
                }
            );
            await seedCtx.OverrideCostAdjustments.AddAsync(
                new OverrideCostAdjustment
                {
                    Id = Guid.NewGuid(),
                    OverrideId = overrideId,
                    AmountUsd = 25m,
                    Reason = "Custom PAT capacity",
                }
            );
            await seedCtx.SaveChangesAsync();
        }

        await using (var platformCtx = CreateNullTenantCtx(connStr))
        {
            var ovrRepo = new FeatureOverrideRepository(platformCtx);
            var costRepo = new OverrideCostRepository(platformCtx);

            var list = await ovrRepo.GetByTenantAsync(tenantId);
            list.Should().HaveCount(1);
            list[0].Value.Should().Be("10");

            var single = await ovrRepo.GetByTenantAndFeatureAsync(
                tenantId,
                feature.Id,
                includeDeleted: false
            );
            single.Should().NotBeNull();

            var tracked = await ovrRepo.GetTrackedByIdAsync(overrideId, includeDeleted: false);
            tracked.Should().NotBeNull();
            tracked!.CostAdjustment.Should().NotBeNull();

            (await costRepo.GetByOverrideIdAsync(overrideId)).Should().NotBeNull();
            (await costRepo.GetByTenantAsync(tenantId)).Should().HaveCount(1);

            var deleted = await ovrRepo.SoftDeleteByTenantAsync(tenantId);
            deleted.Should().Be(1);
            await platformCtx.SaveChangesAsync();
        }

        await using (var afterCtx = CreateNullTenantCtx(connStr))
        {
            var ovrRepo = new FeatureOverrideRepository(afterCtx);
            var costRepo = new OverrideCostRepository(afterCtx);

            (await ovrRepo.GetByTenantAsync(tenantId)).Should().BeEmpty();
            (await costRepo.GetByTenantAsync(tenantId)).Should().BeEmpty();

            await costRepo.UpsertAsync(
                new OverrideCostAdjustment
                {
                    Id = Guid.NewGuid(),
                    OverrideId = overrideId,
                    AmountUsd = 50m,
                    Reason = "Re-enabled PAT cost",
                }
            );
            await afterCtx.SaveChangesAsync();
            var restoredCost = await costRepo.GetByOverrideIdAsync(overrideId);
            restoredCost.Should().NotBeNull();
            restoredCost!.AmountUsd.Should().Be(50m);
        }
    }
}
