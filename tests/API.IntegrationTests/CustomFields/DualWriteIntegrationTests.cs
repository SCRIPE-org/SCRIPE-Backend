using AstraFlow.Assertions;
using Core.Application.Abstractions;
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
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestCommon.Authorization;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 1 Step 1.3 dual-write mechanism, exercised against a real (Testcontainers)
/// Postgres -- the six highest-risk scenarios called out in the task-12 brief:
/// Create's inline twin-mint, Save's dual-write, D12's unmatched-Select-label
/// handling, D17's real concurrent-conflict handling, the historical backfill's
/// idempotency, and the reconciliation query's drift detection. Every handler
/// under test is constructed directly (bypassing DI, same as
/// BackfillFieldDefinitionsIntegrationTests and TenantQueryFilterTests in this
/// same directory/assembly) with REAL repositories wrapping a REAL
/// PostgreSqlCustomFieldsDbContext, and hand-written fakes (never NSubstitute)
/// for the handful of cross-cutting abstractions Tasks 1-11's live handlers now
/// also depend on beyond ICurrentUser/ILocalizer.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class DualWriteIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public DualWriteIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task Create_ShouldPersistCustomFieldFieldDefinitionFieldVersionAndOptions_InOneTransaction()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var beforeUtc = DateTime.UtcNow;

        Guid fieldId;
        await using (var context = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildCreateHandler(context, currentUser);

            var command = new CreateCustomFieldCommand(
                EntityTypeKey,
                "jersey_size",
                "Jersey Size",
                null,
                null,
                null,
                CustomFieldValueType.Select,
                false,
                "Small\nMedium\nLarge",
                0,
                false
            );

            var result = await handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            fieldId = Guid.Parse(result.Value);
        }

        // Fresh context, cross-tenant read -- proves the twin actually committed to
        // the database, not just the first context's own change tracker.
        await using var verifyContext = CreateCustomFieldsContext(null);

        var customField = await verifyContext
            .CustomFields.IgnoreQueryFilters()
            .SingleAsync(c => c.Id == fieldId);
        customField.EntityTypeKey.Should().Be(EntityTypeKey);
        customField.TenantId.Should().Be(tenantId);

        var definition = await verifyContext
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        definition.Status.Should().Be(FieldDefinitionStatus.Published);
        definition.StableKey.Should().Be("jersey_size");

        var version = await verifyContext
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        version.Status.Should().Be(FieldVersionStatus.Published);
        version.ValueType.Should().Be(CustomFieldValueType.Select);
        version.PublishedAtUtc.Should().BeCloseTo(beforeUtc, TimeSpan.FromSeconds(30));

        var options = await verifyContext
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == version.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();
        options.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3");
        options.Select(o => o.LabelEn).Should().Equal("Small", "Medium", "Large");
    }

    [Fact]
    public async Task Save_ShouldPersistCustomFieldValueAndEntityFieldValue_WithTheSameId()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "notes",
            "Notes",
            CustomFieldValueType.Text
        );

        await using (var saveContext = CreateCustomFieldsContext(tenantId))
        {
            var saveHandler = BuildSaveHandler(saveContext, currentUser);

            var result = await saveHandler.Handle(
                new SaveEntityCustomFieldValuesCommand(
                    EntityTypeKey,
                    ownerId.ToString(),
                    new Dictionary<string, object?> { ["notes"] = "hello world" }
                ),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
        }

        await using var verifyContext = CreateCustomFieldsContext(null);

        var customFieldValue = await verifyContext
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        var entityFieldValue = await verifyContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);

        entityFieldValue.Id.Should().Be(customFieldValue.Id); // C3: joined by Id
        entityFieldValue.ValueText.Should().Be("hello world");
        customFieldValue.ValueText.Should().Be("hello world");
    }

    [Fact]
    public async Task Save_ShouldPopulateValueTextButLeaveValueOptionIdNull_ForAnUnmatchedSelectLabel()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "size",
            "Size",
            CustomFieldValueType.Select,
            options: "Small\nMedium"
        );

        // D14: the field's Options string is edited AFTER the FieldOption bundle was
        // minted at Create-time, so "Discontinued" is a legal value against
        // AssignScalar's own validation (matches the live CustomField.Options) but has
        // no corresponding FieldOption row -- exactly the drift D12 exists to survive.
        await using (var editContext = CreateCustomFieldsContext(tenantId))
        {
            var customField = await editContext.CustomFields.SingleAsync(c => c.Id == fieldId);
            customField.Options = "Small\nMedium\nDiscontinued";
            await editContext.SaveChangesAsync();
        }

        await using (var saveContext = CreateCustomFieldsContext(tenantId))
        {
            var saveHandler = BuildSaveHandler(saveContext, currentUser);

            var result = await saveHandler.Handle(
                new SaveEntityCustomFieldValuesCommand(
                    EntityTypeKey,
                    ownerId.ToString(),
                    new Dictionary<string, object?> { ["size"] = "Discontinued" }
                ),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
        }

        await using var verifyContext = CreateCustomFieldsContext(null);
        var entityFieldValue = await verifyContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);

        entityFieldValue.ValueText.Should().Be("Discontinued");
        entityFieldValue.ValueOptionId.Should().BeNull();
    }

    [Fact]
    public async Task Save_ShouldReturnConflictNotThrow_WhenTwoConcurrentFirstSavesRaceForTheSameOwnerAndField()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "jersey_number",
            "Jersey Number",
            CustomFieldValueType.Number
        );

        // Two independently-constructed handler instances, each backed by its own
        // DbContext/connection -- exactly what two concurrent HTTP requests would
        // look like. This proves D17's conflict-handling LOGIC against real
        // Postgres, not a mock standing in for one: the loser's SaveChangesAsync
        // genuinely violates the real unique index, the catch clause's message-sniff
        // fires against Npgsql's real exception wording, and the handler returns
        // Error.Conflict instead of an unhandled exception reaching the caller.
        //
        // This does NOT exercise a retrying execution strategy, and therefore does
        // NOT verify C1's "no explicit transactions, because a retrying strategy
        // would throw" reasoning. This test's own CreateCustomFieldsContext builds
        // its DbContextOptions with a bare .UseNpgsql(...) call (no
        // .EnableRetryOnFailure(...)), and TestWebApplicationFactory.cs explicitly
        // sets EnableRetryOnFailure = false on the test host's DatabaseOptions
        // (TestWebApplicationFactory.cs:79) -- so the retrying strategy that would
        // make a bare BeginTransactionAsync throw is off here. C1's reasoning
        // remains correct by source-level analysis (Core.Infrastructure/Database/
        // DatabaseOptions.cs:51, UnitOfWork.cs:28-31) but is not exercised by this
        // or any other test in this suite.
        // Force both commands to finish their reads and stage inserts before either
        // SaveChanges proceeds. Without this barrier, Task.WhenAll can legally run
        // one complete request before the other loads, turning the second request
        // into an ordinary update instead of testing the unique-index race.
        var saveBarrier = new ConcurrentSaveChangesBarrier(expectedArrivals: 2);
        await using var contextA = CreateCustomFieldsContext(tenantId, saveBarrier);
        await using var contextB = CreateCustomFieldsContext(tenantId, saveBarrier);
        var handlerA = BuildSaveHandler(contextA, currentUser);
        var handlerB = BuildSaveHandler(contextB, currentUser);

        var command = new SaveEntityCustomFieldValuesCommand(
            EntityTypeKey,
            ownerId.ToString(),
            new Dictionary<string, object?> { ["jersey_number"] = 7 }
        );

        var taskA = handlerA.Handle(command, CancellationToken.None);
        var taskB = handlerB.Handle(command, CancellationToken.None);

        var results = await Task.WhenAll(taskA, taskB);

        results.Count(r => r.IsSuccess).Should().Be(1);
        var failure = results.Single(r => !r.IsSuccess);
        failure.Error.Code.Should().Be(ErrorCodes.AlreadyExists);

        await using var verifyContext = CreateCustomFieldsContext(null);
        var valueCount = await verifyContext
            .CustomFieldValues.IgnoreQueryFilters()
            .CountAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        valueCount.Should().Be(1); // the loser never left a row behind

        var entityFieldValueCount = await verifyContext
            .EntityFieldValues.IgnoreQueryFilters()
            .CountAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);
        entityFieldValueCount.Should().Be(1);
    }

    [Fact]
    public async Task Backfill_ShouldBeIdempotent_CreatingZeroNewRowsOnTheSecondRun()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = PlatformMaintenanceUser(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "legacy_notes",
            "Legacy Notes",
            CustomFieldValueType.Text
        );

        // Seed a CustomFieldValue directly, bypassing the live Save handler entirely --
        // simulates a value written before Step 1.3's dual-write shipped (old shape
        // only, no EntityFieldValue twin yet).
        var valueId = Guid.NewGuid();
        await using (var seedContext = CreateCustomFieldsContext(tenantId))
        {
            seedContext.CustomFieldValues.Add(
                new CustomFieldValue
                {
                    Id = valueId,
                    TenantId = tenantId,
                    CustomFieldId = fieldId,
                    EntityTypeKey = EntityTypeKey,
                    OwnerEntityId = ownerId,
                    ValueText = "historical value",
                }
            );
            await seedContext.SaveChangesAsync();
        }

        var firstRun = await RunBackfillAsync(currentUser);
        firstRun.ValuesCreated.Should().Be(1);
        firstRun.SourceValuesScanned.Should().Be(1);

        var secondRun = await RunBackfillAsync(currentUser);
        secondRun.ValuesCreated.Should().Be(0);
        secondRun.ValuesSkippedAlreadyMigrated.Should().Be(1);

        await using var verifyContext = CreateCustomFieldsContext(null);
        var entityFieldValueCount = await verifyContext
            .EntityFieldValues.IgnoreQueryFilters()
            .CountAsync(v => v.Id == valueId);
        entityFieldValueCount.Should().Be(1); // no duplicate row from the second run
    }

    [Fact]
    public async Task Reconcile_ShouldReportRowSetParityFalse_ForADeliberatelySeededDrift()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = PlatformMaintenanceUser(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "legacy_notes",
            "Legacy Notes",
            CustomFieldValueType.Text
        );

        var valueId = Guid.NewGuid();
        await using (var seedContext = CreateCustomFieldsContext(tenantId))
        {
            seedContext.CustomFieldValues.Add(
                new CustomFieldValue
                {
                    Id = valueId,
                    TenantId = tenantId,
                    CustomFieldId = fieldId,
                    EntityTypeKey = EntityTypeKey,
                    OwnerEntityId = ownerId,
                    ValueText = "drift-source",
                }
            );
            await seedContext.SaveChangesAsync();
        }

        var backfillResult = await RunBackfillAsync(currentUser);
        backfillResult.ValuesCreated.Should().Be(1);

        // Deliberately seed the drift: raw context manipulation, not through any
        // handler -- the EntityFieldValue side loses the row the CustomFieldValue
        // side still has.
        await using (var driftContext = CreateCustomFieldsContext(null))
        {
            var entityFieldValue = await driftContext
                .EntityFieldValues.IgnoreQueryFilters()
                .SingleAsync(v => v.Id == valueId);
            driftContext.EntityFieldValues.Remove(entityFieldValue);
            await driftContext.SaveChangesAsync();
        }

        await using var reconcileContext = CreateCustomFieldsContext(null);
        var reconcileHandler = BuildReconcileHandler(reconcileContext);

        var report = await reconcileHandler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        report.IsSuccess.Should().BeTrue();
        report.Value.RowSetParity.Should().BeFalse();
        report.Value.FilteredSourceValueCount.Should().Be(1);
        report.Value.TargetValueCount.Should().Be(0);
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one Text/Select/Number field via the REAL CreateCustomFieldCommandHandler
    /// (so its FieldDefinition/FieldVersion/FieldOption twin exists exactly the way
    /// production would mint it) and returns the new field's raw Id. Uses its own
    /// short-lived context, distinct from whatever context the calling test goes on to
    /// use for Save/Backfill/Reconcile -- matches how a real Create request and a later
    /// Save request never share one HTTP-scoped DbContext either.
    /// </summary>
    private async Task<Guid> CreateFieldAsync(
        Guid tenantId,
        ICurrentUser currentUser,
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
                EntityTypeKey,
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

    private async Task<BackfillEntityFieldValuesResult> RunBackfillAsync(ICurrentUser currentUser)
    {
        await using var context = CreateCustomFieldsContext(null);
        var handler = BuildBackfillHandler(context, currentUser);

        var result = await handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeTrue();

        return result.Value;
    }

    // ------------------------------------------------------------------
    // Handler construction -- every repository + the unit of work below wraps
    // the SAME already-open DbContext passed in, so one Handle() call's writes
    // land in one real Postgres transaction (Global Constraint C4), exactly the
    // property these tests exist to prove.
    // ------------------------------------------------------------------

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

    private static BackfillEntityFieldValuesCommandHandler BuildBackfillHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new BackfillEntityFieldValuesCommandHandler(
            new CustomFieldValueRepository(context),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new EntityFieldValueRepository(context),
            BuildValueTypeHandlerRegistry(),
            currentUser,
            BuildSingleContextScopeFactory(context),
            NullLogger<BackfillEntityFieldValuesCommandHandler>.Instance,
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

    /// <summary>
    /// The backfill handler's per-batch scope only needs the one repository + the
    /// unit of work it actually resolves inside FlushBatchAsync, both backed by the
    /// SAME already-open DbContext this test controls directly -- same idiom (and
    /// same rationale) as BackfillFieldDefinitionsIntegrationTests's own
    /// BuildSingleContextScopeFactory: no per-batch fresh-connection isolation to
    /// verify here (that's the handler's own structural property, already covered
    /// by its unit tests), just that the DATA lands correctly against real Postgres.
    /// </summary>
    private static IServiceScopeFactory BuildSingleContextScopeFactory(
        PostgreSqlCustomFieldsDbContext context
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityFieldValueRepository>(new EntityFieldValueRepository(context));
        services.AddSingleton<ICustomFieldsUnitOfWork>(new CustomFieldsUnitOfWork(context));
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    /// <summary>
    /// The caller the create/save tests run as. Grants exactly <c>person-profiles.update</c>,
    /// the one permission SaveEntityCustomFieldValuesCommandHandler checks.
    /// CreateCustomFieldCommandHandler needs nothing (IsGlobal is false in every command here).
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("dual-write-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("person-profiles.update");

    /// <summary>
    /// The elevated caller the backfill and reconciliation tests run as.
    /// BackfillEntityFieldValuesCommandHandler and ReconcileEntityFieldValuesQueryHandler both
    /// refuse a non-Super-User outright. Note it holds no <c>person-profiles.update</c>: those
    /// tests never call Save, so granting it would be authority the scenario does not use.
    /// </summary>
    private static FakeCurrentUser PlatformMaintenanceUser(Guid? tenantId) =>
        FakeCurrentUser
            .SuperUser()
            .WithUsername("dual-write-integration-test")
            .ForTenant(tenantId);

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(
        Guid? tenantId,
        SaveChangesInterceptor? interceptor = null
    )
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>().UseNpgsql(
                Factory.ConnectionString
            );
        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        var options = optionsBuilder.Options;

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

    private sealed class ConcurrentSaveChangesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _allArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
            {
                _allArrived.TrySetResult();
            }

            await _allArrived.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    // ------------------------------------------------------------------
    // Hand-written fakes (never NSubstitute -- same convention as
    // BackfillFieldDefinitionsIntegrationTests/TenantQueryFilterTests in this
    // directory) for every abstraction beyond ICurrentUser/ILocalizer that the
    // four live handlers under test now also depend on.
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

    /// <summary>Trivial round-trip -- no real encryption, matches the shape the unit
    /// tests configure on their NSubstitute mock (Encrypt/TryDecrypt of a Guid via
    /// its string form) but as a real class instead of a mock.</summary>
    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString();

        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            Guid.TryParse(encryptedId, out var id) ? id : null;

        // Unused by the handlers under test (they only encrypt/decrypt Guid ids), but
        // required by the interface -- trivial round-trips, same "no real encryption"
        // shape as the Guid members above.
        public string EncryptInt(int id) => id.ToString();

        public int DecryptInt(string encryptedId) => int.Parse(encryptedId);

        public string EncryptString(string plainText) => plainText;

        public string DecryptString(string encryptedText) => encryptedText;
    }

    /// <summary>Registers exactly the one entity type these tests need -- same shape
    /// as SaveEntityCustomFieldValuesCommandHandlerTests' own
    /// "contacts.person"/"person-profiles" EntityTypeItem fixture.</summary>
    private sealed class FakeEntityTypeRegistry : IEntityTypeRegistry
    {
        private static readonly EntityTypeItem ContactPerson = new(
            EntityTypeKey,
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
            // No-op: this fake's one entry is fixed at construction; nothing under
            // test calls Register.
        }

        public bool IsRegistered(string key) => key == ContactPerson.Key;

        public EntityTypeItem? Get(string key) => key == ContactPerson.Key ? ContactPerson : null;

        public IReadOnlyList<EntityTypeItem> GetAll() => new[] { ContactPerson };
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

    /// <summary>Unlimited for every tenant/feature -- matches the unit tests' own
    /// convention for this exact fake (GetLimitAsync returning -1).</summary>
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

    /// <summary>Always reports the owner record as existing -- these tests' seeded
    /// "owner" doesn't need to be a real row in another module's table, just needs
    /// the existence gate SaveEntityCustomFieldValuesCommandHandler runs to pass.</summary>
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
