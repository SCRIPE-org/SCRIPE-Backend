using System.Reflection;
using System.Runtime.CompilerServices;
using API.Controllers.DataTransfer;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Validators;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class MultiSheetDagAndPresetTests
{
    [Fact]
    public async Task ListEntitiesAndGetDescriptor_ComputeTopologicalRelatedMultiSheetKeys_PerModuleAndSingletons()
    {
        var tenantId = Guid.NewGuid();
        var providers = new IEntityDataExchangeProvider[]
        {
            // Intentionally registered in reverse/shuffled order to prove topological sort + alpha tie-breaker
            new StubDagProvider(
                "crm.activity",
                "CRM",
                ["crm.account", "crm.lead", "crm.opportunity"],
                "crm.activities"
            ),
            new StubDagProvider(
                "crm.opportunity",
                "CRM",
                ["crm.account", "crm.lead"],
                "crm.opportunities"
            ),
            new StubDagProvider("crm.contact", "CRM", ["crm.account"], "crm.contacts"),
            new StubDagProvider("crm.lead", "CRM", [], "crm.leads"),
            new StubDagProvider("crm.account", "CRM", [], "crm.accounts"),
            new StubDagProvider(
                "contacts.contact-point",
                "Contacts",
                ["contacts.person", "contacts.organization"],
                "contacts.contact_points"
            ),
            new StubDagProvider("contacts.person", "Contacts", [], "contact.persons"),
            new StubDagProvider("contacts.organization", "Contacts", [], "contact.organizations"),
            new StubDagProvider("identity.customer-account", "Identity", [], "customer-accounts"),
            new StubDagProvider("identity.user", "Identity", [], "users"),
            new StubDagProvider("standalone.badge", "Badges", [], "badges"),
        };

        var user = new StubUser(tenantId, null);
        var (orchestrator, _, _) = BuildOrchestrator(tenantId, user, providers);

        var listResult = await orchestrator.ListEntitiesAsync();
        listResult.IsSuccess.Should().BeTrue();

        var byKey = listResult.Value.ToDictionary(
            e => e.EntityKey,
            StringComparer.OrdinalIgnoreCase
        );
        byKey["crm.lead"]
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("crm.account", "crm.contact", "crm.lead", "crm.opportunity", "crm.activity");
        byKey["contacts.contact-point"]
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("contacts.organization", "contacts.person", "contacts.contact-point");
        byKey["identity.customer-account"].RelatedMultiSheetEntityKeys.Should().BeEmpty();
        byKey["identity.user"].RelatedMultiSheetEntityKeys.Should().BeEmpty();
        byKey["standalone.badge"].RelatedMultiSheetEntityKeys.Should().BeEmpty();

        var crmDesc = await orchestrator.GetEntityDescriptorAsync("crm.activity");
        crmDesc.IsSuccess.Should().BeTrue();
        crmDesc
            .Value.RelatedMultiSheetEntityKeys.Should()
            .Equal("crm.account", "crm.contact", "crm.lead", "crm.opportunity", "crm.activity");

        var contactDesc = await orchestrator.GetEntityDescriptorAsync("contacts.contact_point");
        contactDesc.IsSuccess.Should().BeTrue();
        contactDesc
            .Value.RelatedMultiSheetEntityKeys.Should()
            .Equal("contacts.organization", "contacts.person", "contacts.contact-point");

        var badgeDesc = await orchestrator.GetEntityDescriptorAsync("standalone.badge");
        badgeDesc.IsSuccess.Should().BeTrue();
        badgeDesc.Value.RelatedMultiSheetEntityKeys.Should().BeEmpty();
    }

    private sealed class QuotaPoolDagStubProvider(
        string entityKey,
        string owningModule,
        IReadOnlyList<string> parentKeys,
        string permissionPrefix,
        string? quotaResourceType,
        string? quotaFeatureKey
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => entityKey;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: entityKey,
                    OwningModule: owningModule,
                    DisplayNameEn: entityKey,
                    DisplayNameAr: entityKey,
                    DescriptionEn: entityKey,
                    DescriptionAr: entityKey,
                    RequiredFeatureKey: "DataTransfer.Enabled",
                    ModuleImportFeatureKey: $"{owningModule}.Import",
                    RequiredImportPermission: $"{permissionPrefix}.Import",
                    RequiredExportPermission: $"{permissionPrefix}.Export",
                    RequiredCreatePermission: $"{permissionPrefix}.Create",
                    RequiredUpdatePermission: $"{permissionPrefix}.Update",
                    RequiredViewPermission: $"{permissionPrefix}.View",
                    QuotaResourceType: quotaResourceType,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes: [DataExchangeImportMode.Insert, DataExchangeImportMode.Upsert],
                    ParentEntityKeys: parentKeys,
                    Columns:
                    [
                        new(
                            "Name",
                            "Name",
                            "الاسم",
                            DataExchangeColumnType.String,
                            IsRequired: true
                        ),
                    ],
                    QuotaFeatureKey: quotaFeatureKey
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new DataExchangeChunkResult([], 0));

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    [Fact]
    public async Task RelatedMultiSheetKeys_ClustersByGraphEdgesAndSharedQuotaPool_NotSameModuleOnly()
    {
        var tenantId = Guid.NewGuid();
        var clusterProviders = new IEntityDataExchangeProvider[]
        {
            new QuotaPoolDagStubProvider(
                "modx.same-module-isolated",
                "ModX",
                [],
                "modx",
                null,
                null
            ),
            new QuotaPoolDagStubProvider(
                "modx.pool-alpha",
                "ModX",
                [],
                "modx",
                "pool.shared",
                null
            ),
            new QuotaPoolDagStubProvider("mody.pool-beta", "ModY", [], "mody", "pool.shared", null),
            new QuotaPoolDagStubProvider(
                "modz.feature-gamma",
                "ModZ",
                [],
                "modz",
                null,
                "feature.shared"
            ),
            new QuotaPoolDagStubProvider(
                "modw.feature-delta",
                "ModW",
                [],
                "modw",
                null,
                "feature.shared"
            ),
            new QuotaPoolDagStubProvider("modp.parent", "ModP", [], "modp", null, null),
            new QuotaPoolDagStubProvider("modq.child", "ModQ", ["modp.parent"], "modq", null, null),
        };

        var fullUser = new StubUser(tenantId, null);
        var (orch, _, _) = BuildOrchestrator(tenantId, fullUser, clusterProviders);

        var catalogResult = await orch.ListEntitiesAsync();
        catalogResult.IsSuccess.Should().BeTrue();
        var byKey = catalogResult.Value.ToDictionary(
            x => x.EntityKey,
            StringComparer.OrdinalIgnoreCase
        );

        byKey["modx.same-module-isolated"].RelatedMultiSheetEntityKeys.Should().BeEmpty();
        byKey["modx.pool-alpha"]
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("modx.pool-alpha", "mody.pool-beta");
        byKey["modz.feature-gamma"]
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("modw.feature-delta", "modz.feature-gamma");
        byKey["modp.parent"]
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("modp.parent", "modq.child");
    }

    [Fact]
    public async Task RelatedMultiSheetKeys_IncludesTransitiveCrossModuleEdges_AndFiltersByCallerPermissions()
    {
        var tenantId = Guid.NewGuid();
        var crossModuleProviders = new IEntityDataExchangeProvider[]
        {
            new StubDagProvider("modb.sibling", "ModB", [], "modb"),
            new StubDagProvider("modb.child", "ModB", ["moda.root"], "modb"),
            new StubDagProvider("moda.root", "ModA", [], "moda"),
        };

        var fullUser = new StubUser(tenantId, null);
        var (fullOrch, _, _) = BuildOrchestrator(tenantId, fullUser, crossModuleProviders);
        var rootDesc = await fullOrch.GetEntityDescriptorAsync("moda.root");
        rootDesc.IsSuccess.Should().BeTrue();
        rootDesc.Value.RelatedMultiSheetEntityKeys.Should().Equal("moda.root", "modb.child");
        rootDesc.Value.RelatedMultiSheetEntityKeys.Should().NotContain("modb.sibling");

        // Caller permitted only for crm.account and crm.lead (not crm.contact)
        var crmProviders = new IEntityDataExchangeProvider[]
        {
            new StubDagProvider("crm.account", "CRM", [], "crm.accounts"),
            new StubDagProvider("crm.contact", "CRM", ["crm.account"], "crm.contacts"),
            new StubDagProvider("crm.lead", "CRM", [], "crm.leads"),
        };

        var restrictedUser = new StubUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "crm.accounts.view",
                "crm.accounts.export",
                "crm.leads.import",
                "crm.leads.create",
                "crm.leads.view",
            ]
        );
        var (restrictedOrch, _, _) = BuildOrchestrator(tenantId, restrictedUser, crmProviders);

        var leadList = await restrictedOrch.ListEntitiesAsync();
        leadList.IsSuccess.Should().BeTrue();
        leadList
            .Value.Select(e => e.EntityKey)
            .Should()
            .BeEquivalentTo(["crm.account", "crm.lead"]);
        leadList
            .Value.First(e => e.EntityKey == "crm.lead")
            .RelatedMultiSheetEntityKeys.Should()
            .BeEmpty();
        leadList
            .Value.First(e => e.EntityKey == "crm.account")
            .RelatedMultiSheetEntityKeys.Should()
            .BeEmpty();

        var connectedUser = new StubUser(
            tenantId,
            [
                "datatransfer.jobs.view",
                "crm.accounts.view",
                "crm.accounts.export",
                "crm.contacts.import",
                "crm.contacts.create",
                "crm.contacts.view",
            ]
        );
        var (connectedOrch, _, _) = BuildOrchestrator(tenantId, connectedUser, crmProviders);
        var connectedList = await connectedOrch.ListEntitiesAsync();
        connectedList.IsSuccess.Should().BeTrue();
        connectedList
            .Value.Select(e => e.EntityKey)
            .Should()
            .BeEquivalentTo(["crm.account", "crm.contact"]);
        connectedList
            .Value.First(e => e.EntityKey == "crm.account")
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("crm.account", "crm.contact");
        connectedList
            .Value.First(e => e.EntityKey == "crm.contact")
            .RelatedMultiSheetEntityKeys.Should()
            .Equal("crm.account", "crm.contact");

        // Caller permitted only on 1 CRM entity receives empty multi-sheet list
        var singleEntityUser = new StubUser(
            tenantId,
            ["datatransfer.jobs.view", "crm.leads.import", "crm.leads.create"]
        );
        var (singleOrch, _, _) = BuildOrchestrator(tenantId, singleEntityUser, crmProviders);
        var singleDesc = await singleOrch.GetEntityDescriptorAsync("crm.lead");
        singleDesc.IsSuccess.Should().BeTrue();
        singleDesc.Value.RelatedMultiSheetEntityKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task SetDefaultPresetAsync_And_SavePresetAsync_UpdateSingleDefaultPerTenantAndEntity_WithAudit()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var dbName = $"dt-preset-default-{Guid.NewGuid():N}";

        var (orchA, dbA, auditA) = BuildOrchestrator(
            tenantA,
            new StubUser(tenantA, ["datatransfer.presets.view", "datatransfer.presets.manage"]),
            [],
            dbName
        );

        var leadPreset1 = new SavedMappingPreset
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            EntityKey = "crm.lead",
            Name = "Ahly Leads Default",
            ImportMode = "Upsert",
            MappingJson = "[]",
            IsDefault = true,
        };
        var leadPreset2 = new SavedMappingPreset
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            EntityKey = "crm.lead",
            Name = "Ahly Leads Alternate",
            ImportMode = "Insert",
            MappingJson = "[]",
            IsDefault = false,
        };
        var contactPreset = new SavedMappingPreset
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            EntityKey = "crm.contact",
            Name = "Ahly Contacts Default",
            ImportMode = "Upsert",
            MappingJson = "[]",
            IsDefault = true,
        };
        var tenantBPreset = new SavedMappingPreset
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            EntityKey = "crm.lead",
            Name = "Other Club Default",
            ImportMode = "Upsert",
            MappingJson = "[]",
            IsDefault = true,
        };

        dbA.MappingPresets.AddRange(leadPreset1, leadPreset2, contactPreset, tenantBPreset);
        await dbA.SaveChangesAsync();

        var setResult = await orchA.SetDefaultPresetAsync(leadPreset2.Id);
        setResult.IsSuccess.Should().BeTrue();
        setResult.Value.Id.Should().Be(leadPreset2.Id);
        setResult.Value.IsDefault.Should().BeTrue();

        var allPresets = await dbA.MappingPresets.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        allPresets.Single(p => p.Id == leadPreset1.Id).IsDefault.Should().BeFalse();
        allPresets.Single(p => p.Id == leadPreset2.Id).IsDefault.Should().BeTrue();
        allPresets.Single(p => p.Id == contactPreset.Id).IsDefault.Should().BeTrue();
        allPresets.Single(p => p.Id == tenantBPreset.Id).IsDefault.Should().BeTrue();

        await auditA
            .Received(1)
            .LogSecurityEventAsync(
                "DATA_EXCHANGE_PRESET_DEFAULT_SET",
                Arg.Is<string>(s =>
                    s != null && s.Contains(leadPreset2.Id.ToString()) && s.Contains("crm.lead")
                ),
                Arg.Any<CancellationToken>()
            );

        // SavePreset update with IsDefault=true demotes sibling for same entity
        var saveBack = await orchA.SavePresetAsync(
            new SaveMappingPresetRequestDto(
                Id: leadPreset1.Id,
                EntityKey: "CRM.LEAD",
                Name: "Ahly Leads Default",
                ImportMode: DataExchangeImportMode.Upsert,
                Mappings: [],
                IsDefault: true
            )
        );
        saveBack.IsSuccess.Should().BeTrue();
        saveBack.Value.IsDefault.Should().BeTrue();

        var afterSave = await dbA.MappingPresets.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        afterSave.Single(p => p.Id == leadPreset1.Id).IsDefault.Should().BeTrue();
        afterSave.Single(p => p.Id == leadPreset2.Id).IsDefault.Should().BeFalse();

        // Cross-tenant preset cannot be updated
        var crossTenant = await orchA.SetDefaultPresetAsync(tenantBPreset.Id);
        crossTenant.IsFailure.Should().BeTrue();
        crossTenant.Error.Code.Should().Be("DataTransfer.PresetNotFound");

        // Missing manage permission returns Forbidden
        var (viewOnlyOrch, _, _) = BuildOrchestrator(
            tenantA,
            new StubUser(tenantA, ["datatransfer.presets.view"]),
            [],
            dbName
        );
        var forbidden = await viewOnlyOrch.SetDefaultPresetAsync(leadPreset2.Id);
        forbidden.IsFailure.Should().BeTrue();
        forbidden.Error.Code.Should().Be("DataTransfer.Forbidden");

        // Missing tenant context returns TenantRequired
        var (platformOrch, _, _) = BuildOrchestrator(
            null,
            new StubUser(null, ["datatransfer.presets.manage"]),
            [],
            dbName
        );
        var noTenant = await platformOrch.SetDefaultPresetAsync(leadPreset2.Id);
        noTenant.IsFailure.Should().BeTrue();
        noTenant.Error.Code.Should().Be("DataTransfer.TenantRequired");
    }

    [Fact]
    public async Task SetDefaultDataExchangePresetCommand_ValidatorHandlerAndController_EnforceContracts()
    {
        var presetId = Guid.NewGuid();
        var cmd = new SetDefaultDataExchangePresetCommand(presetId);
        cmd.RequiredFeatureName.Should().Be("DataTransfer.Access");
        ((IIdempotentCommand)cmd).IsResponseCacheable.Should().BeTrue();

        var validator = new SetDefaultDataExchangePresetCommandValidator();
        (await validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
        (await validator.ValidateAsync(new SetDefaultDataExchangePresetCommand(Guid.Empty)))
            .IsValid.Should()
            .BeFalse();

        var expectedDto = new DataExchangeSavedPresetDto
        {
            Id = presetId,
            EntityKey = "crm.lead",
            Name = "Default",
            ImportMode = DataExchangeImportMode.Upsert,
            Mappings = [],
            IsDefault = true,
            CreatedAt = DateTime.UtcNow,
        };

        var orchMock = Substitute.For<IDataExchangeOrchestrator>();
        orchMock
            .SetDefaultPresetAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(expectedDto));

        var handler = new SetDefaultDataExchangePresetCommandHandler(orchMock);
        var handled = await handler.Handle(cmd, CancellationToken.None);
        handled.IsSuccess.Should().BeTrue();
        handled.Value.Id.Should().Be(presetId);

        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Is<SetDefaultDataExchangePresetCommand>(c =>
                    c != null && c.PresetId == presetId
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(expectedDto));

        var controller = new DataTransferController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var ok = (await controller.SetDefaultPreset(presetId))
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject;
        ok.Value.Should().BeSameAs(expectedDto);

        var missingId = Guid.NewGuid();
        mediator
            .Send(
                Arg.Is<SetDefaultDataExchangePresetCommand>(c =>
                    c != null && c.PresetId == missingId
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<DataExchangeSavedPresetDto>(
                    Error.NotFound("DataTransfer.PresetNotFound", "Not found")
                )
            );
        var notFound = (await controller.SetDefaultPreset(missingId))
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject;
        notFound.StatusCode.Should().Be(StatusCodes.Status404NotFound);

        var method = typeof(DataTransferController).GetMethod(
            nameof(DataTransferController.SetDefaultPreset)
        )!;
        var httpPost = method.GetCustomAttribute<HttpPostAttribute>();
        httpPost!.Template.Should().Be("presets/{id:guid}/default");
        var perm = method.GetCustomAttribute<PermissionRequiredAttribute>();
        perm!.Permission.Should().Be("datatransfer.presets.manage");
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        IAuditService AuditService
    ) BuildOrchestrator(
        Guid? tenantId,
        ICurrentUser currentUser,
        IEnumerable<IEntityDataExchangeProvider> providers,
        string? dbName = null
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(dbName ?? $"dt-dag-test-{Guid.NewGuid():N}")
            .Options;
        var db = new PostgreSqlDataTransferDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);

        var auditService = Substitute.For<IAuditService>();

        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            new InMemoryBlobStorage(),
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            auditService,
            NullLogger<DataExchangeOrchestrator>.Instance
        );

        return (orchestrator, db, auditService);
    }

    private sealed class StubDagProvider(
        string entityKey,
        string owningModule,
        IReadOnlyList<string> parentKeys,
        string permissionPrefix
    ) : IEntityDataExchangeProvider
    {
        public string EntityKey => entityKey;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: entityKey,
                    OwningModule: owningModule,
                    DisplayNameEn: entityKey,
                    DisplayNameAr: entityKey,
                    DescriptionEn: entityKey,
                    DescriptionAr: entityKey,
                    RequiredFeatureKey: string.Empty,
                    ModuleImportFeatureKey: string.Empty,
                    RequiredImportPermission: $"{permissionPrefix}.import",
                    RequiredExportPermission: $"{permissionPrefix}.export",
                    RequiredCreatePermission: $"{permissionPrefix}.create",
                    RequiredUpdatePermission: $"{permissionPrefix}.update",
                    RequiredViewPermission: $"{permissionPrefix}.view",
                    QuotaResourceType: null,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes: [DataExchangeImportMode.Insert, DataExchangeImportMode.Upsert],
                    ParentEntityKeys: parentKeys,
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "Name",
                            "Name",
                            "الاسم",
                            DataExchangeColumnType.String
                        ),
                    ]
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new DataExchangeChunkResult([], 0));

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.Yield();
            yield break;
        }
    }

    private sealed class StubUser(Guid? tenantId, IEnumerable<string>? explicitPermissions)
        : ICurrentUser
    {
        private readonly HashSet<string>? _perms = explicitPermissions is null
            ? null
            : new HashSet<string>(explicitPermissions, StringComparer.OrdinalIgnoreCase);

        public Guid? Id => Guid.Parse("22222222-2222-2222-2222-222222222222");
        public string? Username => "dag-test";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => tenantId;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => _perms ?? [];
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) =>
            _perms is null || _perms.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            HasPermission(permission) && targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) => true;

        public string? GetClaim(string claimType) => null;
    }

    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        public Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        ) => Task.FromResult($"{container}/{fileName}");

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult<Stream?>(null);

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(false);

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"memory://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(false);
    }
}
