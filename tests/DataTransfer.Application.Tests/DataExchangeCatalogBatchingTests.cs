using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using DataTransfer.Domain.Entities;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace DataTransfer.Application.Tests;

public sealed class DataExchangeCatalogBatchingTests
{
    private static (
        DataExchangeOrchestrator Orchestrator,
        IFeatureChecker FeatureChecker,
        IQuotaCounterService QuotaCounter,
        IEntityDataExchangeProvider LeadProvider,
        IEntityDataExchangeProvider ContactProvider,
        IEntityDataExchangeProvider AccountProvider
    ) CreateOrchestrator(Guid tenantId)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        var dbOptions = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase($"dx-catalog-{Guid.NewGuid():N}")
            .Options;
        var db = new PostgreSqlDataTransferDbContext(
            dbOptions,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );

        var leadProvider = Substitute.For<IEntityDataExchangeProvider>();
        leadProvider.EntityKey.Returns("crm.lead");
        leadProvider
            .GetDescriptorAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new ValueTask<DataExchangeEntityDescriptor>(
                    new DataExchangeEntityDescriptor(
                        EntityKey: "crm.lead",
                        OwningModule: "CRM",
                        DisplayNameEn: "Leads",
                        DisplayNameAr: "العملاء المحتملون",
                        DescriptionEn: "Leads",
                        DescriptionAr: "العملاء المحتملون",
                        RequiredFeatureKey: "CRM.Enabled",
                        ModuleImportFeatureKey: "CRM.Enabled",
                        RequiredImportPermission: "crm.leads.import",
                        RequiredExportPermission: "crm.leads.export",
                        RequiredCreatePermission: "crm.leads.create",
                        RequiredUpdatePermission: "crm.leads.update",
                        RequiredViewPermission: "crm.leads.view",
                        QuotaResourceType: "crm-lead",
                        SupportsBulkAutoCreateLookup: false,
                        SupportsIdentityOnboardingModes: false,
                        SupportedModes:
                        [
                            DataExchangeImportMode.Insert,
                            DataExchangeImportMode.Upsert,
                        ],
                        ParentEntityKeys: [],
                        Columns:
                        [
                            new DataExchangeColumnDescriptor(
                                "Name",
                                "Name",
                                "الاسم",
                                DataExchangeColumnType.String,
                                IsRequired: true
                            ),
                        ],
                        QuotaFeatureKey: "CRM.Leads.MaxPerTenant"
                    )
                )
            );
        leadProvider.GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>()).Returns(12);

        var contactProvider = Substitute.For<IEntityDataExchangeProvider>();
        contactProvider.EntityKey.Returns("crm.contact");
        contactProvider
            .GetDescriptorAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new ValueTask<DataExchangeEntityDescriptor>(
                    new DataExchangeEntityDescriptor(
                        EntityKey: "crm.contact",
                        OwningModule: "CRM",
                        DisplayNameEn: "Contacts",
                        DisplayNameAr: "جهات الاتصال",
                        DescriptionEn: "Contacts",
                        DescriptionAr: "جهات الاتصال",
                        RequiredFeatureKey: "CRM.Enabled",
                        ModuleImportFeatureKey: "CRM.Enabled",
                        RequiredImportPermission: "crm.contacts.import",
                        RequiredExportPermission: "crm.contacts.export",
                        RequiredCreatePermission: "crm.contacts.create",
                        RequiredUpdatePermission: "crm.contacts.update",
                        RequiredViewPermission: "crm.contacts.view",
                        QuotaResourceType: "Contacts",
                        SupportsBulkAutoCreateLookup: false,
                        SupportsIdentityOnboardingModes: false,
                        SupportedModes:
                        [
                            DataExchangeImportMode.Insert,
                            DataExchangeImportMode.Upsert,
                        ],
                        ParentEntityKeys: [],
                        Columns:
                        [
                            new DataExchangeColumnDescriptor(
                                "FullName",
                                "FullName",
                                "الاسم",
                                DataExchangeColumnType.String,
                                IsRequired: true
                            ),
                        ],
                        QuotaFeatureKey: "Contacts.Contacts.MaxPerTenant"
                    )
                )
            );
        contactProvider
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(30);

        var accountProvider = Substitute.For<IEntityDataExchangeProvider>();
        accountProvider.EntityKey.Returns("crm.account");
        accountProvider
            .GetDescriptorAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new ValueTask<DataExchangeEntityDescriptor>(
                    new DataExchangeEntityDescriptor(
                        EntityKey: "crm.account",
                        OwningModule: "CRM",
                        DisplayNameEn: "Accounts",
                        DisplayNameAr: "الحسابات",
                        DescriptionEn: "Accounts",
                        DescriptionAr: "الحسابات",
                        RequiredFeatureKey: "CRM.Enabled",
                        ModuleImportFeatureKey: "CRM.Enabled",
                        RequiredImportPermission: "crm.accounts.import",
                        RequiredExportPermission: "crm.accounts.export",
                        RequiredCreatePermission: "crm.accounts.create",
                        RequiredUpdatePermission: "crm.accounts.update",
                        RequiredViewPermission: "crm.accounts.view",
                        QuotaResourceType: "Contacts",
                        SupportsBulkAutoCreateLookup: false,
                        SupportsIdentityOnboardingModes: false,
                        SupportedModes:
                        [
                            DataExchangeImportMode.Insert,
                            DataExchangeImportMode.Upsert,
                        ],
                        ParentEntityKeys: [],
                        Columns:
                        [
                            new DataExchangeColumnDescriptor(
                                "Name",
                                "Name",
                                "الاسم",
                                DataExchangeColumnType.String,
                                IsRequired: true
                            ),
                        ],
                        QuotaFeatureKey: "Contacts.Contacts.MaxPerTenant"
                    )
                )
            );
        accountProvider
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(30);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    [
                        "DataTransfer.Access",
                        "DataTransfer.Import",
                        "DataTransfer.Export",
                        "CRM.Enabled",
                    ],
                    StringComparer.OrdinalIgnoreCase
                )
            );
        featureChecker
            .GetLimitAsync(tenantId, "CRM.Leads.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(100);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    ["crm-lead"] = new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue),
                    ["Contacts"] = new QuotaStatusSnapshot(true, 28, 2, 100, 70),
                }
            );

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var customFields = Substitute.For<ICustomFieldBatchDataExchangeBridge>();
        customFields
            .GetCustomFieldColumnsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<DataExchangeColumnDescriptor>());

        var orchestrator = new DataExchangeOrchestrator(
            db,
            [leadProvider, contactProvider, accountProvider],
            Substitute.For<ISpreadsheetStreamEngine>(),
            Substitute.For<IBlobStorage>(),
            currentUser,
            featureChecker,
            quotaCounter,
            fls,
            customFields,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance
        );

        return (
            orchestrator,
            featureChecker,
            quotaCounter,
            leadProvider,
            contactProvider,
            accountProvider
        );
    }

    [Fact]
    public async Task ListEntities_AndGetDescriptor_ZeroEnsureCounterWrites_BatchesQuotas_AndDeduplicatesSharedContacts()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, features, quotas, leads, contacts, accounts) = CreateOrchestrator(
            tenantId
        );

        var result = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(3);

        var contactSummary = result.Value.Single(e => e.EntityKey == "crm.contact");
        contactSummary.RemainingQuotaSlots.Should().Be(70);
        contactSummary.QuotaMaxLimit.Should().Be(100);

        // Zero GET write-path side effects
        await quotas
            .DidNotReceive()
            .EnsureCounterAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );

        // Batched feature flag & quota checks (zero per-entity IsEnabledAsync / GetQuotaStatusAsync N+1)
        await features
            .Received(2)
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            );
        await features
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await quotas
            .Received(1)
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            );
        await quotas
            .DidNotReceive()
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());

        // Unlimited (-1) CRM lead skips live usage count on GET
        await leads
            .DidNotReceive()
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>());

        // Shared "Contacts" live usage count executes ONCE across crm.contact + crm.account
        var totalContactCalls =
            contacts
                .ReceivedCalls()
                .Count(c =>
                    c.GetMethodInfo().Name
                    == nameof(IEntityDataExchangeProvider.GetCurrentUsageCountAsync)
                )
            + accounts
                .ReceivedCalls()
                .Count(c =>
                    c.GetMethodInfo().Name
                    == nameof(IEntityDataExchangeProvider.GetCurrentUsageCountAsync)
                );
        totalContactCalls.Should().Be(1);

        // Descriptor endpoint also executes 0 EnsureCounterAsync writes
        var descResult = await orchestrator.GetEntityDescriptorAsync(
            "crm.contact",
            CancellationToken.None
        );
        descResult.IsSuccess.Should().BeTrue();
        descResult.Value.QuotaRemainingSlots.Should().Be(70);
        await quotas
            .DidNotReceive()
            .EnsureCounterAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ListEntities_WhenIncludeQuotasFalse_SkipsAllQuotaCounterAndLiveUsageCalls()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, features, quotas, leads, contacts, accounts) = CreateOrchestrator(
            tenantId
        );

        var result = await orchestrator.ListEntitiesAsync(
            includeQuotas: false,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(3);
        result
            .Value.All(e => e.RemainingQuotaSlots is null && e.QuotaMaxLimit is null)
            .Should()
            .BeTrue();

        await quotas
            .DidNotReceive()
            .GetQuotaStatusesByTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            );
        await quotas
            .DidNotReceive()
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await quotas
            .DidNotReceive()
            .EnsureCounterAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await features
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await leads
            .DidNotReceive()
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>());
        await contacts
            .DidNotReceive()
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>());
        await accounts
            .DidNotReceive()
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetReadOnlyQuotaSnapshot_UsesIncreasedLiveFeatureLimit_AndAppliesPoolCapSeparately()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, features, quotas, _, contacts, accounts) = CreateOrchestrator(tenantId);

        // Tenant quota increased 10 -> 20 while persisted counter still holds stale MaxLimit=10, Used=9
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(20);
        contacts.GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>()).Returns(9);
        accounts.GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>()).Returns(9);
        quotas
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    ["crm-lead"] = new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue),
                    ["Contacts"] = new QuotaStatusSnapshot(true, 9, 0, 10, 1),
                }
            );

        var catalogResult = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );
        catalogResult.IsSuccess.Should().BeTrue();
        var contactSummary = catalogResult.Value.Single(e => e.EntityKey == "crm.contact");
        contactSummary.QuotaMaxLimit.Should().Be(20);
        contactSummary.RemainingQuotaSlots.Should().Be(11);

        var descResult = await orchestrator.GetEntityDescriptorAsync(
            "crm.contact",
            CancellationToken.None
        );
        descResult.IsSuccess.Should().BeTrue();
        descResult.Value.QuotaMaxLimit.Should().Be(20);
        descResult.Value.QuotaRemainingSlots.Should().Be(11);

        // When pool cap has only 1 remaining slot, report 1 remaining while preserving MaxLimit=20
        quotas
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    ["crm-lead"] = new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue),
                    ["Contacts"] = new QuotaStatusSnapshot(
                        IsEnforced: true,
                        Used: 9,
                        Reserved: 0,
                        MaxLimit: 10,
                        RemainingSlots: 1,
                        PoolRootTenantId: Guid.NewGuid(),
                        PoolMax: 50,
                        PoolUsage: 49
                    ),
                }
            );

        var pooledCatalogResult = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );
        pooledCatalogResult.IsSuccess.Should().BeTrue();
        var pooledSummary = pooledCatalogResult.Value.Single(e => e.EntityKey == "crm.contact");
        pooledSummary.QuotaMaxLimit.Should().Be(20);
        pooledSummary.RemainingQuotaSlots.Should().Be(1);
    }

    [Fact]
    public async Task GetReadOnlyQuotaSnapshot_WhenFeatureLimitIsUnlimited_IgnoresStaleFiniteCounterUnlessPooled()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, features, quotas, leads, _, _) = CreateOrchestrator(tenantId);

        // Stale exhausted finite counter while live feature limit is unlimited (-1)
        features
            .GetLimitAsync(tenantId, "CRM.Leads.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        quotas
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    ["crm-lead"] = new QuotaStatusSnapshot(true, 50, 0, 50, 0),
                    ["Contacts"] = new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue),
                }
            );

        var unpooledCatalog = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );
        unpooledCatalog.IsSuccess.Should().BeTrue();
        var unpooledLead = unpooledCatalog.Value.Single(e => e.EntityKey == "crm.lead");
        unpooledLead.QuotaMaxLimit.Should().BeNull();
        unpooledLead.RemainingQuotaSlots.Should().BeNull();

        var unpooledDesc = await orchestrator.GetEntityDescriptorAsync(
            "crm.lead",
            CancellationToken.None
        );
        unpooledDesc.IsSuccess.Should().BeTrue();
        unpooledDesc.Value.QuotaMaxLimit.Should().BeNull();
        unpooledDesc.Value.QuotaRemainingSlots.Should().BeNull();

        await leads
            .DidNotReceive()
            .GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>());

        // Pooled cap still enforces poolMax & poolRemaining cleanly when featureLimit is -1
        quotas
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<string, QuotaStatusSnapshot>(StringComparer.OrdinalIgnoreCase)
                {
                    ["crm-lead"] = new QuotaStatusSnapshot(
                        IsEnforced: true,
                        Used: 50,
                        Reserved: 0,
                        MaxLimit: 50,
                        RemainingSlots: 0,
                        PoolRootTenantId: Guid.NewGuid(),
                        PoolMax: 50,
                        PoolUsage: 49
                    ),
                    ["Contacts"] = new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue),
                }
            );

        var pooledCatalog = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );
        pooledCatalog.IsSuccess.Should().BeTrue();
        var pooledLead = pooledCatalog.Value.Single(e => e.EntityKey == "crm.lead");
        pooledLead.QuotaMaxLimit.Should().Be(50);
        pooledLead.RemainingQuotaSlots.Should().Be(1);
    }

    [Fact]
    public async Task GetReadOnlyQuotaSnapshot_WhenQuotaLookupFailsClosed_PreservesZeroCapacityInsteadOfLiveFeatureLimit()
    {
        var tenantId = Guid.NewGuid();
        var (orchestrator, features, quotas, _, contacts, _) = CreateOrchestrator(tenantId);

        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(20);
        contacts.GetCurrentUsageCountAsync(tenantId, Arg.Any<CancellationToken>()).Returns(9);
        quotas
            .GetQuotaStatusesByTenantAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyDictionary<string, QuotaStatusSnapshot>?)null);
        quotas
            .GetQuotaStatusAsync(tenantId, "Contacts", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 0,
                    Reserved: 0,
                    MaxLimit: 0,
                    RemainingSlots: 0,
                    IsLookupFailure: true
                )
            );
        quotas
            .GetQuotaStatusAsync(tenantId, "crm-lead", Arg.Any<CancellationToken>())
            .Returns(
                new QuotaStatusSnapshot(
                    IsEnforced: true,
                    Used: 0,
                    Reserved: 0,
                    MaxLimit: 0,
                    RemainingSlots: 0,
                    IsLookupFailure: true
                )
            );

        var catalogResult = await orchestrator.ListEntitiesAsync(
            includeQuotas: true,
            CancellationToken.None
        );
        catalogResult.IsSuccess.Should().BeTrue();
        var contactSummary = catalogResult.Value.Single(e => e.EntityKey == "crm.contact");
        contactSummary.QuotaMaxLimit.Should().Be(0);
        contactSummary.RemainingQuotaSlots.Should().Be(0);

        var descResult = await orchestrator.GetEntityDescriptorAsync(
            "crm.contact",
            CancellationToken.None
        );
        descResult.IsSuccess.Should().BeTrue();
        descResult.Value.QuotaMaxLimit.Should().Be(0);
        descResult.Value.QuotaRemainingSlots.Should().Be(0);
    }
}
