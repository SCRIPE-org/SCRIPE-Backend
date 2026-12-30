using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestCommon.Authorization;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 1 Step 1.4 read cutover, exercised against a real (Testcontainers) Postgres --
/// the six scenarios called out in the task-7 brief: the config-driven kill switch's
/// safe default, the per-tenant flag actually flipping the read source, per-tenant
/// isolation (a flag enabled for one tenant must not leak to another), the bulk
/// variant's GetByOwnersAsync wiring, DeleteCustomFieldCommandHandler's twin cascade
/// (Task 1), and ReconcileEntityFieldValuesQuery's entity-type filter (Task 6). Same
/// structural convention as DualWriteIntegrationTests.cs in this directory: every
/// handler under test is constructed directly (bypassing DI) with REAL repositories
/// wrapping a REAL PostgreSqlCustomFieldsDbContext, and hand-written fakes (never
/// NSubstitute) for the cross-cutting abstractions these handlers depend on.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class ReadCutoverIntegrationTests : BaseIntegrationTest
{
    /// <summary>The canary entity type this plan actually registered for the cutover (Task 3).</summary>
    private const string CanaryEntityType = "communication.message-template";

    /// <summary>A second, unrelated entity type -- only scenario 6 (the reconcile entity-type
    /// filter) needs two distinct types' worth of rows to prove the filter actually filters.</summary>
    private const string SecondEntityType = "contacts.person";

    public ReadCutoverIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task Get_ShouldReturnOldShapeValue_WhenCutoverConfigKillSwitchIsOff_EvenIfThePerTenantFlagIsOn()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );
        var valueId = await SaveValueAndReturnValueIdAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            ownerId,
            "subject",
            "old-shape-value"
        );

        // Deliberately diverge the new shape from what the dual-write just wrote, so a
        // handler that mistakenly reads it would be caught red-handed instead of the
        // assertion passing by coincidence (both shapes holding the same value).
        await DriftNewShapeValueAsync(valueId, "new-shape-value");

        // The per-tenant flag IS enabled here -- this proves the config kill switch
        // alone (CustomFieldsCutoverOptions.Enabled = false, the default) is what
        // keeps the read on the old shape, not merely "nobody flipped the per-tenant
        // flag." This is exactly the fail-open gap Task 4's own review round found and
        // fixed: without this synchronous, guaranteed-safe check running first, an
        // unreachable/misconfigured IFeatureChecker could cut over every tenant with
        // zero operator action.
        var featureChecker = new FakeCutoverFeatureChecker().Enable(
            tenantId,
            CustomFieldsCutoverFlags.FlagNameFor(CanaryEntityType)
        );
        var cutoverOptions = Options.Create(new CustomFieldsCutoverOptions()); // Enabled defaults to false

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildGetHandler(context, currentUser, featureChecker, cutoverOptions);

        var result = await handler.Handle(
            new GetEntityCustomFieldValuesQuery(CanaryEntityType, ownerId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Single(f => f.Key == "subject").Value.Should().Be("old-shape-value");
    }

    [Fact]
    public async Task Get_ShouldReturnNewShapeValue_WhenCutoverEnabledForTheCallersTenant()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );
        var valueId = await SaveValueAndReturnValueIdAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            ownerId,
            "subject",
            "old-shape-value"
        );
        await DriftNewShapeValueAsync(valueId, "new-shape-value");

        var featureChecker = new FakeCutoverFeatureChecker().Enable(
            tenantId,
            CustomFieldsCutoverFlags.FlagNameFor(CanaryEntityType)
        );
        var cutoverOptions = Options.Create(new CustomFieldsCutoverOptions { Enabled = true });

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildGetHandler(context, currentUser, featureChecker, cutoverOptions);

        var result = await handler.Handle(
            new GetEntityCustomFieldValuesQuery(CanaryEntityType, ownerId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Single(f => f.Key == "subject").Value.Should().Be("new-shape-value");
    }

    [Fact]
    public async Task Get_ShouldReturnOldShapeValue_WhenCutoverFlagIsEnabledOnlyForADifferentTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );
        var valueId = await SaveValueAndReturnValueIdAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            ownerId,
            "subject",
            "old-shape-value"
        );
        await DriftNewShapeValueAsync(valueId, "new-shape-value");

        // The config kill switch is ON and the per-tenant flag is ON -- just not for
        // THIS tenant. Proves the flag is a real per-tenant-per-entity-type gate, not
        // a global toggle that happens to be keyed by tenant in name only.
        var featureChecker = new FakeCutoverFeatureChecker().Enable(
            otherTenantId,
            CustomFieldsCutoverFlags.FlagNameFor(CanaryEntityType)
        );
        var cutoverOptions = Options.Create(new CustomFieldsCutoverOptions { Enabled = true });

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildGetHandler(context, currentUser, featureChecker, cutoverOptions);

        var result = await handler.Handle(
            new GetEntityCustomFieldValuesQuery(CanaryEntityType, ownerId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Single(f => f.Key == "subject").Value.Should().Be("old-shape-value");
    }

    [Fact]
    public async Task GetBulk_ShouldReadNewShapePerOwner_WhenCutoverEnabled_OneOwnerWithAValueOneWithNone()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerWithValue = Guid.NewGuid();
        var ownerWithNoValue = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );
        var versionId = await GetPublishedVersionIdAsync(fieldId);

        // A new-shape-ONLY row -- no CustomFieldValue counterpart exists for this
        // owner at all. If the bulk handler fell back to the old shape for any
        // reason, this owner would come back null, not this value -- so a non-null
        // match below is itself the proof GetByOwnersAsync (Task 2) is really being
        // called end to end, not just unit-tested against a mock.
        await using (var seedContext = CreateCustomFieldsContext(tenantId))
        {
            seedContext.EntityFieldValues.Add(
                new EntityFieldValue
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    EntityTypeKey = CanaryEntityType,
                    OwnerEntityId = ownerWithValue,
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueText = "bulk-new-shape-value",
                }
            );
            await seedContext.SaveChangesAsync();
        }
        // ownerWithNoValue: deliberately nothing seeded, in either shape.

        var featureChecker = new FakeCutoverFeatureChecker().Enable(
            tenantId,
            CustomFieldsCutoverFlags.FlagNameFor(CanaryEntityType)
        );
        var cutoverOptions = Options.Create(new CustomFieldsCutoverOptions { Enabled = true });

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildBulkGetHandler(context, currentUser, featureChecker, cutoverOptions);

        var result = await handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery(
                CanaryEntityType,
                new[] { ownerWithValue.ToString(), ownerWithNoValue.ToString() }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.ValuesByOwnerId[ownerWithValue.ToString()]["subject"]
            .Should()
            .Be("bulk-new-shape-value");
        result.Value.ValuesByOwnerId[ownerWithNoValue.ToString()]["subject"].Should().BeNull();
    }

    [Fact]
    public async Task Delete_ShouldSoftDeleteBothTheCustomFieldAndItsFieldDefinitionTwin()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId).WithPermissions("custom-fields.delete");

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );

        await using (var context = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildDeleteHandler(context, currentUser);

            // FakeIdEncryptionService's Encrypt/Decrypt is a trivial Guid<->string
            // round trip, so the raw id doubles as its own "encrypted" form here --
            // same convention DualWriteIntegrationTests uses for owner ids.
            var result = await handler.Handle(
                new DeleteCustomFieldCommand(fieldId.ToString()),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
        }

        await using var verifyContext = CreateCustomFieldsContext(null);

        var customField = await verifyContext
            .CustomFields.IgnoreQueryFilters()
            .SingleAsync(c => c.Id == fieldId);
        customField.IsDeleted.Should().BeTrue();

        var fieldDefinition = await verifyContext
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        fieldDefinition.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task Reconcile_WithEntityTypeFilter_ShouldOnlyCountRowsForTheRequestedType()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);

        // Two entity types' worth of dual-written rows -- the filtered call below
        // must only see the canary type's one row, not both types' two.
        await CreateFieldAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            "subject",
            "Subject",
            CustomFieldValueType.Text
        );
        await SaveValueAndReturnValueIdAsync(
            tenantId,
            currentUser,
            CanaryEntityType,
            Guid.NewGuid(),
            "subject",
            "canary-value"
        );

        await CreateFieldAsync(
            tenantId,
            currentUser,
            SecondEntityType,
            "notes",
            "Notes",
            CustomFieldValueType.Text
        );
        await SaveValueAndReturnValueIdAsync(
            tenantId,
            currentUser,
            SecondEntityType,
            Guid.NewGuid(),
            "notes",
            "other-type-value"
        );

        await using var reconcileContext = CreateCustomFieldsContext(null);
        var reconcileHandler = BuildReconcileHandler(reconcileContext);

        var report = await reconcileHandler.Handle(
            new ReconcileEntityFieldValuesQuery(CanaryEntityType),
            CancellationToken.None
        );

        report.IsSuccess.Should().BeTrue();
        report.Value.FilteredSourceValueCount.Should().Be(1);
        report.Value.TargetValueCount.Should().Be(1);
        report.Value.RowSetParity.Should().BeTrue();
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one Text field via the REAL CreateCustomFieldCommandHandler (so its
    /// FieldDefinition/FieldVersion twin exists exactly the way production would mint
    /// it) and returns the new field's raw Id. Same idiom as DualWriteIntegrationTests'
    /// own CreateFieldAsync, parametrized by entity type since this file needs two.
    /// </summary>
    private async Task<Guid> CreateFieldAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        string entityTypeKey,
        string key,
        string labelEn,
        CustomFieldValueType valueType,
        string? options = null
    )
    {
        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildCreateHandler(context, currentUser);

        var result = await handler.Handle(
            new CreateCustomFieldCommand(
                entityTypeKey,
                key,
                labelEn,
                null,
                null,
                null,
                valueType,
                false,
                options,
                0,
                false
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        return Guid.Parse(result.Value);
    }

    /// <summary>
    /// Saves one value through the REAL SaveEntityCustomFieldValuesCommandHandler
    /// (dual-writing both CustomFieldValue and EntityFieldValue in lockstep, same as
    /// production), then looks up and returns the resulting CustomFieldValue.Id --
    /// which also IS the EntityFieldValue.Id (C3: joined by Id) -- so a caller can
    /// deliberately drift the new shape afterwards via DriftNewShapeValueAsync.
    /// </summary>
    private async Task<Guid> SaveValueAndReturnValueIdAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        string entityTypeKey,
        Guid ownerId,
        string key,
        object value
    )
    {
        await using (var context = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildSaveHandler(context, currentUser);

            var result = await handler.Handle(
                new SaveEntityCustomFieldValuesCommand(
                    entityTypeKey,
                    ownerId.ToString(),
                    new Dictionary<string, object?> { [key] = value }
                ),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
        }

        await using var verifyContext = CreateCustomFieldsContext(null);
        var row = await verifyContext
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.OwnerEntityId == ownerId);
        return row.Id;
    }

    /// <summary>
    /// Deliberately makes the new-shape (EntityFieldValue) row diverge from the
    /// old-shape (CustomFieldValue) row the dual-write just wrote in lockstep -- raw
    /// context manipulation, not through any handler, same idiom as
    /// DualWriteIntegrationTests' own Reconcile drift test. Lets each Get/GetBulk
    /// scenario prove WHICH shape a handler actually read from, instead of a test
    /// that would pass even if the handler read the wrong one by coincidence.
    /// </summary>
    private async Task DriftNewShapeValueAsync(Guid valueId, string driftedText)
    {
        await using var context = CreateCustomFieldsContext(null);
        var entityFieldValue = await context
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == valueId);
        entityFieldValue.ValueText = driftedText;
        await context.SaveChangesAsync();
    }

    private async Task<Guid> GetPublishedVersionIdAsync(Guid fieldDefinitionId)
    {
        await using var context = CreateCustomFieldsContext(null);
        var version = await context
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldDefinitionId);
        return version.Id;
    }

    // ------------------------------------------------------------------
    // Handler construction -- every repository wraps the SAME already-open
    // DbContext passed in, same convention as DualWriteIntegrationTests.
    // ------------------------------------------------------------------

    private static GetEntityCustomFieldValuesQueryHandler BuildGetHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOptions<CustomFieldsCutoverOptions> cutoverOptions
    )
    {
        return new GetEntityCustomFieldValuesQueryHandler(
            new CustomFieldRepository(context),
            new CustomFieldValueRepository(context),
            new EntityFieldValueRepository(context),
            new FakeEntityTypeRegistry(),
            new FakeEntityExistenceRegistry(),
            currentUser,
            new FakeIdEncryptionService(),
            new PassthroughLocalizer(),
            featureChecker,
            cutoverOptions,
            new[] { new FakeCanaryModuleFeatureProvider() },
            BuildValueTypeHandlerRegistry(),
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            new FieldVisibilityRuleLoader(
                new FieldVersionRepository(context),
                new FieldVisibilityRuleRepository(context)
            ),
            new FieldVisibilityEvaluator()
        );
    }

    private static GetBulkEntityCustomFieldValuesQueryHandler BuildBulkGetHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOptions<CustomFieldsCutoverOptions> cutoverOptions
    )
    {
        return new GetBulkEntityCustomFieldValuesQueryHandler(
            new CustomFieldRepository(context),
            new CustomFieldValueRepository(context),
            new EntityFieldValueRepository(context),
            new FakeEntityTypeRegistry(),
            new FakeEntityExistenceRegistry(),
            currentUser,
            new FakeIdEncryptionService(),
            new PassthroughLocalizer(),
            featureChecker,
            cutoverOptions,
            new[] { new FakeCanaryModuleFeatureProvider() },
            BuildValueTypeHandlerRegistry(),
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            new FieldVisibilityRuleLoader(
                new FieldVersionRepository(context),
                new FieldVisibilityRuleRepository(context)
            ),
            new FieldVisibilityEvaluator()
        );
    }

    private static DeleteCustomFieldCommandHandler BuildDeleteHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new DeleteCustomFieldCommandHandler(
            new CustomFieldRepository(context),
            new FieldDefinitionRepository(context),
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            currentUser,
            // Wave 6 row 6.3's deletion gate, wired to the REAL probe against this test's real
            // context -- not a substitute. These tests delete definitions that genuinely hold values
            // in Postgres, so a stubbed probe would report zero and quietly skip the very gate the
            // production path now runs.
            new FieldUsageProbe(
                new EntityFieldValueRepository(context),
                new CustomFieldValueRepository(context)
            ),
            new PassthroughLocalizer()
        );
    }

    private static ReconcileEntityFieldValuesQueryHandler BuildReconcileHandler(
        PostgreSqlCustomFieldsDbContext context
    )
    {
        return new ReconcileEntityFieldValuesQueryHandler(
            new CustomFieldValueRepository(context),
            new EntityFieldValueRepository(context),
            new FieldOptionRepository(context),
            new FieldVersionRepository(context),
            new EntityFieldValueOptionRepository(context),
            BuildValueTypeHandlerRegistry(),
            new FakeEntityTypeRegistry(),
            // The reconcile handler is gated on IsSuperUser; PlatformMaintenanceUser is the
            // one caller in this file that holds the role, so these tests keep exercising the
            // reconciliation report rather than the gate. The gate itself is covered by
            // Authorization/CustomFieldsSuperUserGateTests.
            PlatformMaintenanceUser(null),
            new PassthroughLocalizer()
        );
    }

    private static CreateCustomFieldCommandHandler BuildCreateHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        var registry = BuildValueTypeHandlerRegistry();
        return new CreateCustomFieldCommandHandler(
            new CustomFieldRepository(context),
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            new FakeEntityTypeRegistry(),
            new PassthroughLocalizer(),
            new FakeFeatureChecker(),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new FieldDefinitionBundleBuilder(registry),
            registry,
            new FieldGroupRepository(context),
            new FakeFieldRestrictionQuery(),
            new NonScopeIntegrationTestPolicy(currentUser)
        );
    }

    private static SaveEntityCustomFieldValuesCommandHandler BuildSaveHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new SaveEntityCustomFieldValuesCommandHandler(
            new CustomFieldRepository(context),
            new CustomFieldValueRepository(context),
            new FakeEntityTypeRegistry(),
            new FakeEntityExistenceRegistry(),
            currentUser,
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            new PassthroughLocalizer(),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new EntityFieldValueRepository(context),
            new EntityFieldValueOptionRepository(context),
            BuildValueTypeHandlerRegistry(),
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            new FieldVisibilityRuleLoader(
                new FieldVersionRepository(context),
                new FieldVisibilityRuleRepository(context)
            ),
            new FieldVisibilityEvaluator()
        );
    }

    /// <summary>
    /// Real registry + real handlers (Task 7, Wave 2 Step 2.1) -- same
    /// "construct directly, no mocks" convention as every other dependency this file
    /// builds by hand. A single PassthroughLocalizer instance is fine to share across
    /// the 4 handlers that need ILocalizer: it's stateless.
    /// </summary>
    private static IValueTypeHandlerRegistry BuildValueTypeHandlerRegistry()
    {
        var localizer = new PassthroughLocalizer();
        return new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(localizer),
                new BooleanValueTypeHandler(localizer),
                new DateValueTypeHandler(localizer),
                new SelectValueTypeHandler(localizer),
            }
        );
    }

    /// <summary>
    /// The caller these tests run as. This file registers two entity types -- the canary
    /// <c>communication.message-template</c> and an unrelated <c>contact.person</c> -- and its
    /// scenarios read and write values on both, so all four value permissions are granted and
    /// no more. The read handlers check <c>{resource}.view</c>; the save handler checks
    /// <c>{resource}.update</c>.
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("read-cutover-integration-test")
            .ForTenant(tenantId)
            .WithPermissions(
                "message-templates.view",
                "message-templates.update",
                "person-profiles.view",
                "person-profiles.update"
            );

    /// <summary>
    /// The elevated caller the reconciliation handler is constructed with.
    /// ReconcileEntityFieldValuesQueryHandler refuses a non-Super-User outright, and it is
    /// the only thing in this file that requires the role.
    /// </summary>
    private static FakeCurrentUser PlatformMaintenanceUser(Guid? tenantId) =>
        FakeCurrentUser
            .SuperUser()
            .WithUsername("read-cutover-integration-test")
            .ForTenant(tenantId);

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            new DatabaseOptions
            {
                Provider = "PostgreSql",
                ConnectionString = Factory.ConnectionString,
            },
            ValuesEditor(tenantId)
        );
    }

    // ------------------------------------------------------------------
    // Hand-written fakes (never NSubstitute -- same convention as
    // DualWriteIntegrationTests/BackfillFieldDefinitionsIntegrationTests/
    // TenantQueryFilterTests in this directory) for every abstraction the
    // handlers under test depend on.
    // ------------------------------------------------------------------

    private sealed class PassthroughLocalizer : ILocalizer
    {
        public string this[string key] => key;
        public string this[string key, object args] => key;

        public string Entity(string entityName) => entityName;

        public string NotFound(string entityName) => $"{entityName} not found";

        public string AlreadyExists(string entityName) => $"{entityName} already exists";

        public string Required(string fieldName) => $"{fieldName} is required";

        public string InvalidFormat(string fieldName) => $"{fieldName} format is invalid";

        public string CreateSuccess(string entityName) => $"{entityName} created successfully";

        public string UpdateSuccess(string entityName) => $"{entityName} updated successfully";

        public string DeleteSuccess(string entityName) => $"{entityName} deleted successfully";

        public string Plural(string key, int count, object? args = null) => key;

        public string CurrentLanguage => "en";
    }

    /// <summary>Trivial round-trip -- no real encryption, same shape as
    /// DualWriteIntegrationTests' own fake.</summary>
    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString();

        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            Guid.TryParse(encryptedId, out var id) ? id : null;

        public string EncryptInt(int id) => id.ToString();

        public int DecryptInt(string encryptedId) => int.Parse(encryptedId);

        public string EncryptString(string plainText) => plainText;

        public string DecryptString(string encryptedText) => encryptedText;
    }

    /// <summary>Registers the two entity types this file's scenarios need: the
    /// canary type this plan actually cut over (Task 3), and one unrelated second
    /// type scenario 6's filter test needs to prove it filters anything at all.</summary>
    private sealed class FakeEntityTypeRegistry : IEntityTypeRegistry
    {
        private static readonly EntityTypeItem MessageTemplate = new(
            CanaryEntityType,
            "Communication",
            "Message Template",
            "قالب الرسالة",
            "message-templates"
        );

        private static readonly EntityTypeItem ContactPerson = new(
            SecondEntityType,
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );

        public void Register(
            string key,
            string owningModule,
            string displayNameEn,
            string displayNameAr,
            string permissionResource,
            bool hasFrontendScreen = true
        )
        {
            // No-op: this fake's entries are fixed at construction; nothing under
            // test calls Register.
        }

        public bool IsRegistered(string key) =>
            key == MessageTemplate.Key || key == ContactPerson.Key;

        public EntityTypeItem? Get(string key) =>
            key switch
            {
                CanaryEntityType => MessageTemplate,
                SecondEntityType => ContactPerson,
                _ => null,
            };

        public IReadOnlyList<EntityTypeItem> GetAll() => new[] { MessageTemplate, ContactPerson };
    }

    private sealed class FakeFieldRestrictionQuery : IFieldRestrictionQuery
    {
        // Always empty: none of the tests in this file exercise Tier 1 ruling R6's
        // required-vs-restricted guard (CreateCustomFieldCommandHandler /
        // UpdateCustomFieldCommandHandler), including the cases here that DO
        // construct a command with IsRequired: true -- those must keep succeeding,
        // which "nothing is restricted anywhere" is the correct default for.
        public Task<IReadOnlySet<string>> GetFieldsRestrictedByAnyoneAsync(
            string permissionResource,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
    }

    /// <summary>Unlimited for every tenant/feature -- used for CreateCustomFieldCommandHandler's
    /// OWN feature check (a field-count limit, unrelated to the read-cutover flag). Same
    /// convention as DualWriteIntegrationTests' own fake of this exact name.</summary>
    private sealed class FakeFeatureChecker : IFeatureChecker
    {
        public Task<bool> IsEnabledAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(true);

        public Task<int> GetLimitAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(-1);

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(0);
    }

    /// <summary>
    /// The read-cutover flag itself, hand-written and configurable per (tenant,
    /// feature name) pair -- this is the actual mechanism under test in scenarios
    /// 1-4, distinct from FakeFeatureChecker above (which always says yes for
    /// Create's unrelated field-count-limit check). Defaults every pair to
    /// disabled; a scenario opts specific (tenant, flag) pairs in via Enable(...).
    /// </summary>
    private sealed class FakeCutoverFeatureChecker : IFeatureChecker
    {
        private readonly HashSet<(Guid TenantId, string FeatureName)> _enabledFlags = new();

        public FakeCutoverFeatureChecker Enable(Guid tenantId, string featureName)
        {
            _enabledFlags.Add((tenantId, featureName));
            return this;
        }

        public Task<bool> IsEnabledAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(_enabledFlags.Contains((tenantId, featureName)));

        public Task<int> GetLimitAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(-1);

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(0);
    }

    /// <summary>
    /// Step 1.4 final-review Fix 2: registers only the canary entity type's cutover
    /// flag -- the code-level allow-list guard both Get handlers now check before
    /// ever calling IFeatureChecker. Every scenario in this file that exercises the
    /// cutover branch uses CanaryEntityType, so this is sufficient; no scenario here
    /// needs to prove the "unregistered entity type" case (that's covered by the
    /// pure-unit tests in GetEntityCustomFieldValuesQueryHandlerTests/
    /// GetBulkEntityCustomFieldValuesQueryHandlerTests).
    /// </summary>
    private sealed class FakeCanaryModuleFeatureProvider : IModuleFeatureProvider
    {
        public string ModuleName => "CustomFields";

        public IReadOnlyList<FeatureDefinition> GetFeatures() =>
            [
                new(
                    CustomFieldsCutoverFlags.FlagNameFor(CanaryEntityType),
                    "Cutover",
                    "تحويل",
                    ValueType: "Boolean",
                    DefaultValue: "false"
                ),
            ];
    }

    /// <summary>Always reports the owner record as existing -- same convention as
    /// DualWriteIntegrationTests' own fake of this exact name.</summary>
    private sealed class FakeEntityExistenceRegistry : IEntityExistenceRegistry
    {
        // True for every key, matching ExistsAsync below: this fake exists so the owner-record check
        // is never the reason a value-type test fails.
        public bool CanAnswerFor(string entityTypeKey) => true;

        public Task<bool> ExistsAsync(
            string entityTypeKey,
            Guid entityId,
            Guid? tenantId,
            CancellationToken ct
        ) => Task.FromResult(true);

        public Task<IReadOnlySet<Guid>> ExistsBatchAsync(
            string entityTypeKey,
            IReadOnlyCollection<Guid> entityIds,
            Guid? tenantId,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlySet<Guid>>(entityIds.ToHashSet());
    }
}
