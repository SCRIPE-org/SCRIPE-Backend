using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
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
/// Wave 2 Step 2.1 (the <c>IValueTypeHandler</c> port, Tasks 1-10), exercised against a
/// real (Testcontainers) Postgres. This is a REGRESSION suite, not new functional
/// coverage: every scenario here proves that routing the module's live write/read paths
/// through <c>IValueTypeHandlerRegistry</c> (instead of the two inline
/// <c>switch (definition.ValueType)</c> statements the registry replaced) produced
/// byte-identical observable behavior to what <c>DualWriteIntegrationTests.cs</c>/
/// <c>ReadCutoverIntegrationTests.cs</c> already proved BEFORE this plan's port -- a real
/// save through the registry-driven <see cref="SaveEntityCustomFieldValuesCommandHandler"/>
/// followed by a real read through the registry-driven
/// <see cref="GetEntityCustomFieldValuesQueryHandler"/>/
/// <see cref="GetBulkEntityCustomFieldValuesQueryHandler"/>, for each of the 5
/// <see cref="CustomFieldValueType"/> members, round-trips the exact value submitted.
/// Same structural convention as the other 3 files in this directory: every handler
/// under test is constructed directly (bypassing DI) with REAL repositories wrapping a
/// REAL <see cref="PostgreSqlCustomFieldsDbContext"/>, and hand-written fakes (never
/// NSubstitute) for the cross-cutting abstractions these handlers depend on. Every
/// scenario writes through one context instance, disposes it, then reads back through a
/// freshly-opened context instance -- never asserting against the same in-memory context
/// a write went through.
///
/// Two scenarios go beyond a plain round-trip, both pinning a specific finding from this
/// plan's own task history against a real database rather than only a mocked unit test:
///
/// - <see cref="CreateAndUpdate_ShouldRejectTheSameInvalidSelectOptionsPayload_Identically"/>
///   re-runs Task 9's Create/Update Options-ownership-validation scenario. Task 9's own
///   investigation found the two handlers were ALREADY byte-for-byte behaviorally
///   identical in current source (no live drift existed to fix) -- see
///   task-9-report.md's "Drift investigation" section -- but Task 9 still collapsed both
///   onto the one shared, registry-driven <c>SelectOptionsOwnership.ValidateOptionsOwnership</c>
///   method to close the FUTURE drift risk of two hand-copies of the same rule. This
///   scenario is that collapse's own real-database proof: submitting the identical
///   invalid payload to both Create and Update against a real Postgres instance and
///   asserting byte-identical rejection (same <see cref="Error"/> record, via record
///   equality).
/// - <see cref="Save_ThenGet_ShouldRoundTripBlankStringAsClearedNull_ForANonRequiredField"/>
///   proves Task 7's D35-ruled blank-string-clears behavior end to end against a real
///   database: submitting <c>""</c> for a non-required field is deliberate, ruled
///   behavior (task-7-report.md's "Fix round" section; reports/
///   SCRIPE_CustomFields_Wave2_Step2.1_ValueTypeHandler_Pre_Plan_Analysis.md's D35) that
///   clears the stored value to null rather than storing a literal empty string or
///   rejecting the request -- already covered by Task 7's own unit-level pinning tests,
///   this is the real-database companion proof.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class ValueTypeHandlerIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public ValueTypeHandlerIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    // ------------------------------------------------------------------
    // One save + one read per value type -- the core regression proof.
    // ------------------------------------------------------------------

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripTextValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(tenantId, currentUser, "notes", "Notes", CustomFieldValueType.Text);
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["notes"] = "hello world" }
        );

        var values = await GetValuesAsync(tenantId, currentUser, ownerId);
        values.Single(v => v.Key == "notes").Value.Should().Be("hello world");
    }

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripNumberValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "jersey_number",
            "Jersey Number",
            CustomFieldValueType.Number
        );
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["jersey_number"] = 12.5m }
        );

        var values = await GetValuesAsync(tenantId, currentUser, ownerId);
        values.Single(v => v.Key == "jersey_number").Value.Should().Be(12.5m);
    }

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripBooleanValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "is_captain",
            "Is Captain",
            CustomFieldValueType.Boolean
        );
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["is_captain"] = true }
        );

        var values = await GetValuesAsync(tenantId, currentUser, ownerId);
        values.Single(v => v.Key == "is_captain").Value.Should().Be(true);
    }

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripDateValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();
        var joinedOn = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "joined_on",
            "Joined On",
            CustomFieldValueType.Date
        );
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["joined_on"] = joinedOn }
        );

        var values = await GetValuesAsync(tenantId, currentUser, ownerId);
        var stored = values.Single(v => v.Key == "joined_on").Value;
        stored.Should().NotBeNull();
        stored.Should().Be(DateOnly.FromDateTime(joinedOn));
    }

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripSelectValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "size",
            "Size",
            CustomFieldValueType.Select,
            options: "Small\nMedium\nLarge"
        );
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["size"] = "Medium" }
        );

        var values = await GetValuesAsync(tenantId, currentUser, ownerId);
        values.Single(v => v.Key == "size").Value.Should().Be("Medium");
    }

    // ------------------------------------------------------------------
    // GetBulk: the same registry-driven read path via
    // GetBulkEntityCustomFieldValuesQueryHandler, all 5 types in one request, plus an
    // owner with zero saved values to prove the bulk handler degrades to null per-cell
    // rather than throwing (matches ReadCutoverIntegrationTests' own "ownerWithNoValue"
    // convention).
    // ------------------------------------------------------------------

    [Fact]
    public async Task SaveThenGetBulk_ShouldRoundTripAllFiveValueTypes_ForOneOwner_AndReturnNullsForAnUnsavedOwner()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerWithValues = Guid.NewGuid();
        var ownerWithNoValues = Guid.NewGuid();
        var joinedOn = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        await CreateFieldAsync(tenantId, currentUser, "notes", "Notes", CustomFieldValueType.Text);
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "score",
            "Score",
            CustomFieldValueType.Number
        );
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "is_active",
            "Is Active",
            CustomFieldValueType.Boolean
        );
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "joined_on",
            "Joined On",
            CustomFieldValueType.Date
        );
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "tier",
            "Tier",
            CustomFieldValueType.Select,
            options: "Bronze\nSilver\nGold"
        );

        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerWithValues,
            new Dictionary<string, object?>
            {
                ["notes"] = "owner A notes",
                ["score"] = 7.25m,
                ["is_active"] = true,
                ["joined_on"] = joinedOn,
                ["tier"] = "Gold",
            }
        );
        // ownerWithNoValues: deliberately nothing saved, in either shape.

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildBulkGetHandler(context, currentUser);

        var result = await handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery(
                EntityTypeKey,
                new[] { ownerWithValues.ToString(), ownerWithNoValues.ToString() }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();

        var rowA = result.Value.ValuesByOwnerId[ownerWithValues.ToString()];
        rowA["notes"].Should().Be("owner A notes");
        rowA["score"].Should().Be(7.25m);
        rowA["is_active"].Should().Be(true);
        rowA["joined_on"].Should().Be(DateOnly.FromDateTime(joinedOn));
        rowA["tier"].Should().Be("Gold");

        var rowB = result.Value.ValuesByOwnerId[ownerWithNoValues.ToString()];
        rowB["notes"].Should().BeNull();
        rowB["score"].Should().BeNull();
        rowB["is_active"].Should().BeNull();
        rowB["joined_on"].Should().BeNull();
        rowB["tier"].Should().BeNull();
    }

    // ------------------------------------------------------------------
    // Task 9 re-run: Create/Update Options-ownership-validation parity, against a real
    // database. See the class doc comment for what Task 9 actually found (no live drift
    // in current source) and why this scenario still earns its place.
    // ------------------------------------------------------------------

    [Fact]
    public async Task CreateAndUpdate_ShouldRejectTheSameInvalidSelectOptionsPayload_Identically()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId).WithPermissions("custom-fields.update");

        // Case 1: a Select field submitted with no Options at all. Create must reject
        // with Required/optionsRequired; the identical submission through Update
        // (against an existing, already-valid Select field) must reject with the exact
        // same Error -- same Code, same Message, same Type -- pinning Task 9's collapse
        // of the two independently-hand-copied "Select must carry Options" checks onto
        // one shared, registry-driven method
        // (SelectOptionsOwnership.ValidateOptionsOwnership).
        Result<string> createSelectMissingOptions;
        await using (var createContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildCreateHandler(createContext, currentUser);
            createSelectMissingOptions = await handler.Handle(
                new CreateCustomFieldCommand(
                    EntityTypeKey,
                    "rank_missing_options",
                    "Rank",
                    null,
                    null,
                    null,
                    CustomFieldValueType.Select,
                    false,
                    null,
                    0,
                    false
                ),
                CancellationToken.None
            );
        }
        createSelectMissingOptions.IsSuccess.Should().BeFalse();
        createSelectMissingOptions.Error.Code.Should().Be(ErrorCodes.Required);

        var validSelectFieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "rank",
            "Rank",
            CustomFieldValueType.Select,
            options: "Low\nHigh"
        );

        Result updateSelectMissingOptions;
        await using (var updateContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(updateContext, currentUser);
            updateSelectMissingOptions = await handler.Handle(
                new UpdateCustomFieldCommand(
                    validSelectFieldId.ToString(),
                    "Rank",
                    null,
                    null,
                    null,
                    false,
                    null,
                    0,
                    true
                ),
                CancellationToken.None
            );
        }
        updateSelectMissingOptions.IsSuccess.Should().BeFalse();

        // Record equality: proves Code, Message, AND Type all match, not just one field.
        updateSelectMissingOptions.Error.Should().Be(createSelectMissingOptions.Error);

        // Case 2: the mirror-image invalid input -- a non-Select field submitted WITH
        // Options -- exercising the OTHER half of the shared check (InvalidFormat/
        // optionsNotAllowed).
        Result<string> createTextWithOptions;
        await using (var createContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildCreateHandler(createContext, currentUser);
            createTextWithOptions = await handler.Handle(
                new CreateCustomFieldCommand(
                    EntityTypeKey,
                    "notes_with_options",
                    "Notes",
                    null,
                    null,
                    null,
                    CustomFieldValueType.Text,
                    false,
                    "a\nb",
                    0,
                    false
                ),
                CancellationToken.None
            );
        }
        createTextWithOptions.IsSuccess.Should().BeFalse();
        createTextWithOptions.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        var validTextFieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "comment",
            "Comment",
            CustomFieldValueType.Text
        );

        Result updateTextWithOptions;
        await using (var updateContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(updateContext, currentUser);
            updateTextWithOptions = await handler.Handle(
                new UpdateCustomFieldCommand(
                    validTextFieldId.ToString(),
                    "Comment",
                    null,
                    null,
                    null,
                    false,
                    "a\nb",
                    0,
                    true
                ),
                CancellationToken.None
            );
        }
        updateTextWithOptions.IsSuccess.Should().BeFalse();
        updateTextWithOptions.Error.Should().Be(createTextWithOptions.Error);
    }

    // ------------------------------------------------------------------
    // Task 7 / D35 re-run: blank-string-clears semantics, against a real database.
    // ------------------------------------------------------------------

    [Fact]
    public async Task Save_ThenGet_ShouldRoundTripBlankStringAsClearedNull_ForANonRequiredField()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "shirt_size",
            "Shirt Size",
            CustomFieldValueType.Text
        );
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["shirt_size"] = "original" }
        );

        var afterFirstSave = await GetValuesAsync(tenantId, currentUser, ownerId);
        afterFirstSave.Single(v => v.Key == "shirt_size").Value.Should().Be("original");

        // D35: "" for a non-required field is a deliberate clear, not a literal empty
        // string and not a validation error -- the save must succeed AND the stored
        // value must come back null on the next real read, not "".
        await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["shirt_size"] = "" }
        );

        var afterClear = await GetValuesAsync(tenantId, currentUser, ownerId);
        afterClear.Single(v => v.Key == "shirt_size").Value.Should().BeNull();
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one field via the REAL CreateCustomFieldCommandHandler (so its
    /// FieldDefinition/FieldVersion/FieldOption twin exists exactly the way production
    /// would mint it) and returns the new field's raw Id. Same idiom as
    /// DualWriteIntegrationTests/ReadCutoverIntegrationTests/
    /// DefinitionDualWriteIntegrationTests' own CreateFieldAsync in this directory.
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

    /// <summary>
    /// Saves 1+ values in a single Handle() call through the REAL
    /// SaveEntityCustomFieldValuesCommandHandler (full replace semantics, dual-writing
    /// both CustomFieldValue and EntityFieldValue in lockstep, same as production) --
    /// its own short-lived context, distinct from whatever context the calling test
    /// goes on to use for the following read, same convention as this directory's other
    /// 3 files.
    /// </summary>
    private async Task SaveValuesAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        Guid ownerId,
        Dictionary<string, object?> values
    )
    {
        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildSaveHandler(context, currentUser);

        var result = await handler.Handle(
            new SaveEntityCustomFieldValuesCommand(EntityTypeKey, ownerId.ToString(), values),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    /// <summary>
    /// Reads one owner's values through the REAL GetEntityCustomFieldValuesQueryHandler,
    /// its own fresh context (never the context a preceding SaveValuesAsync call wrote
    /// through -- the fresh-context re-query pattern this whole file follows). The
    /// cutover kill switch defaults to Enabled = false (CustomFieldsCutoverOptions'
    /// own default), so this always reads the OLD (CustomFieldValue) shape -- the read
    /// path this task's own port touched is the SAME registry-driven Project() call
    /// regardless of which shape it reads from, and the cutover mechanism itself is
    /// already covered end to end by ReadCutoverIntegrationTests.cs, not this file's
    /// concern to re-prove.
    /// </summary>
    private async Task<IReadOnlyList<EntityCustomFieldValueResponse>> GetValuesAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        Guid ownerId
    )
    {
        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildGetHandler(context, currentUser);

        var result = await handler.Handle(
            new GetEntityCustomFieldValuesQuery(EntityTypeKey, ownerId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    // ------------------------------------------------------------------
    // Handler construction -- every repository + the unit of work below wraps the SAME
    // already-open DbContext passed in, so one Handle() call's writes land in one real
    // Postgres transaction (Global Constraint C4). Same convention as this directory's
    // other 3 files.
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

    private static UpdateCustomFieldCommandHandler BuildUpdateHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new UpdateCustomFieldCommandHandler(
            new CustomFieldRepository(context),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            currentUser,
            new PassthroughLocalizer(),
            BuildValueTypeHandlerRegistry(),
            new FieldGroupRepository(context),
            new FakeEntityTypeRegistry(),
            new FakeFieldRestrictionQuery(),
            new FieldVisibilityRuleLoader(
                new FieldVersionRepository(context),
                new FieldVisibilityRuleRepository(context)
            ),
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

    private static GetEntityCustomFieldValuesQueryHandler BuildGetHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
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
            new FakeFeatureChecker(),
            Options.Create(new CustomFieldsCutoverOptions()), // Enabled defaults to false -- old shape
            Array.Empty<IModuleFeatureProvider>(),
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
        ICurrentUser currentUser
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
            new FakeFeatureChecker(),
            Options.Create(new CustomFieldsCutoverOptions()), // Enabled defaults to false -- old shape
            Array.Empty<IModuleFeatureProvider>(),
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

    /// <summary>
    /// Real registry + real handlers (Tasks 1-6, Wave 2 Step 2.1) -- same
    /// "construct directly, no mocks" convention as every other dependency this file
    /// builds by hand, and identical to the other 3 files in this directory. A single
    /// PassthroughLocalizer instance is fine to share across the 4 handlers that need
    /// ILocalizer: it's stateless.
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
    /// The caller these tests run as. Grants exactly the two value permissions this file's
    /// handlers check for <c>contact.person</c>: <c>person-profiles.view</c> for the single and
    /// bulk read handlers, <c>person-profiles.update</c> for the save handler. Create and Update
    /// need nothing at handler level.
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("value-type-handler-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("person-profiles.view", "person-profiles.update");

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
    // Hand-written fakes (never NSubstitute -- same convention as every other file in
    // this directory) for every abstraction the handlers under test depend on.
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

    /// <summary>Trivial round-trip -- no real encryption, same shape as every other
    /// file in this directory's own fake.</summary>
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

    /// <summary>Registers exactly the one entity type these tests need -- same shape
    /// as DualWriteIntegrationTests'/DefinitionDualWriteIntegrationTests' own fixture.</summary>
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

    /// <summary>Unlimited for every tenant/feature -- matches the other 3 files' own
    /// convention for this exact fake (GetLimitAsync returning -1). Used for both
    /// Create's field-count-limit check and (never actually invoked, since the cutover
    /// kill switch defaults to disabled) the Get handlers' cutover flag check.</summary>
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

    /// <summary>Always reports the owner record as existing -- same convention as the
    /// other 3 files' own fake of this exact name.</summary>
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
