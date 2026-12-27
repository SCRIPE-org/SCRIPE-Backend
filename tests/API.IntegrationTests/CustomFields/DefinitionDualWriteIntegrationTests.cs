using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestCommon.Authorization;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 1 Step 1.5 Part A (D27/D28), exercised against a real (Testcontainers)
/// Postgres -- the four scenarios called out in the task-6 brief: Update's
/// Label/Placeholder/SortOrder/IsRequired/IsActive propagation into the
/// FieldDefinition/FieldVersion twin, editing a Select field's Options
/// replacing the real FieldOption rows (including the two-Handle-call
/// shrink-then-grow re-entrancy pattern that took Task 3 three rounds to get
/// right), SweepOrphanedFieldDefinitionTwinsCommandHandler against a real
/// soft-deleted CustomField whose twin was left live, and
/// RepairFieldDefinitionTwinsCommandHandler against a real stale twin. Same
/// structural convention as DualWriteIntegrationTests.cs/
/// ReadCutoverIntegrationTests.cs in this directory: every handler under test
/// is constructed directly (bypassing DI) with REAL repositories wrapping a
/// REAL PostgreSqlCustomFieldsDbContext, and hand-written fakes (never
/// NSubstitute) for the cross-cutting abstractions these handlers depend on.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class DefinitionDualWriteIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public DefinitionDualWriteIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task Update_ShouldPropagateLabelPlaceholderSortOrderIsRequiredIsActive_ToARealFieldDefinitionAndFieldVersion()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = DefinitionEditor(tenantId);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "jersey_notes",
            "Jersey Notes",
            CustomFieldValueType.Text,
            labelAr: "ملاحظات القميص",
            placeholderEn: "Enter notes",
            placeholderAr: "أدخل الملاحظات"
        );

        await using (var updateContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(updateContext, currentUser);

            // FakeIdEncryptionService's Encrypt/Decrypt is a trivial Guid<->string
            // round trip, so the raw id doubles as its own "encrypted" form here --
            // same convention DualWriteIntegrationTests/ReadCutoverIntegrationTests use.
            var command = new UpdateCustomFieldCommand(
                fieldId.ToString(),
                "Jersey Notes Updated",
                "ملاحظات محدثة",
                "Updated placeholder EN",
                "محدث AR",
                true,
                null, // Text field: Options must stay null
                5,
                false
            );

            var result = await handler.Handle(command, CancellationToken.None);
            result.IsSuccess.Should().BeTrue();
        }

        // Fresh context, cross-request read -- proves the mirrored edits actually
        // committed to the database, not just the first context's own change tracker.
        await using var verifyContext = CreateCustomFieldsContext(null);

        var twin = await verifyContext
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        twin.LabelEn.Should().Be("Jersey Notes Updated");
        twin.LabelAr.Should().Be("ملاحظات محدثة");
        twin.IsRequired.Should().BeTrue();
        twin.SortOrder.Should().Be(5);
        twin.IsActive.Should().BeFalse();

        var version = await verifyContext
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        version.PlaceholderEn.Should().Be("Updated placeholder EN");
        version.PlaceholderAr.Should().Be("محدث AR");
    }

    [Fact]
    public async Task Update_ShouldReplaceRealFieldOptionRows_WhenEditingASelectFieldsOptions()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = DefinitionEditor(tenantId);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "size",
            "Size",
            CustomFieldValueType.Select,
            options: "Small\nMedium\nLarge"
        );

        await using (var updateContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(updateContext, currentUser);

            // Shrinks 3 options down to 2 AND relabels the 2 survivors -- opt-1/
            // opt-2 are matched-and-updated in place, opt-3 ("Large") becomes
            // surplus.
            var command = new UpdateCustomFieldCommand(
                fieldId.ToString(),
                "Size",
                null,
                null,
                null,
                false,
                "Tiny\nHuge",
                0,
                true
            );

            var result = await handler.Handle(command, CancellationToken.None);
            result.IsSuccess.Should().BeTrue();
        }

        // Fresh context, re-queried after dispose -- same technique Step 1.4's
        // Delete scenario used to prove the write actually committed.
        await using var verifyContext = CreateCustomFieldsContext(null);
        var version = await verifyContext
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        var options = await verifyContext
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == version.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();

        // Task-3 fix round 2: surplus is Deactivated in place, never
        // DeleteRange'd -- FieldOption is ISoftDeletable and the
        // (FieldVersionId, Key) unique index has no HasFilter on any
        // provider, so the row still physically exists.
        options.Should().HaveCount(3);

        var active = options.Where(o => o.Status == FieldOptionStatus.Active).ToList();
        active.Select(o => o.Key).Should().Equal("opt-1", "opt-2");
        active.Select(o => o.LabelEn).Should().Equal("Tiny", "Huge"); // new options present

        var surplus = options.Single(o => o.Key == "opt-3");
        surplus.Status.Should().Be(FieldOptionStatus.Deactivated); // old option gone from the active set
        surplus.LabelEn.Should().Be("Large"); // preserved historical row, not hard-deleted

        options
            .Should()
            .NotContain(o =>
                o.Status == FieldOptionStatus.Active
                && (o.LabelEn == "Small" || o.LabelEn == "Medium" || o.LabelEn == "Large")
            );
    }

    /// <summary>
    /// The single most valuable scenario a REAL database can prove that a mock
    /// cannot (per this program's own history -- Task 3's FieldOption reconcile
    /// took 3 fix rounds to land): TWO separate Handle() calls against the SAME
    /// real database, shrink then grow, reintroducing the exact same positional
    /// keys a still-deactivated-but-not-deleted row already occupies. If the
    /// reconcile ever regressed to minting a fresh row for an already-occupied
    /// (FieldVersionId, Key) slot instead of matching-and-reactivating it,
    /// Npgsql's real unique index would throw a genuine DbUpdateException on the
    /// second Handle() call's SaveChangesAsync -- a failure mode no mock
    /// repository's Update()/AddRangeAsync() call tracking can ever reproduce.
    /// </summary>
    [Fact]
    public async Task Update_ShouldReactivateDeactivatedOptions_AcrossTwoSeparateHandleCallsAgainstTheSameRealDatabase()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = DefinitionEditor(tenantId);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "position",
            "Position",
            CustomFieldValueType.Select,
            options: "Old1\nOld2\nOld3"
        ); // mints opt-1/opt-2/opt-3

        // Handle call #1 (its own context/connection/transaction): shrink 3
        // options down to 1. opt-2/opt-3 become surplus and are DEACTIVATED,
        // never DeleteRange'd.
        await using (var shrinkContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(shrinkContext, currentUser);
            var command = new UpdateCustomFieldCommand(
                fieldId.ToString(),
                "Position",
                null,
                null,
                null,
                false,
                "New1",
                0,
                true
            );

            var result = await handler.Handle(command, CancellationToken.None);
            result.IsSuccess.Should().BeTrue();
        }

        Guid opt2IdAfterShrink;
        Guid opt3IdAfterShrink;
        await using (var midContext = CreateCustomFieldsContext(null))
        {
            var version = await midContext
                .FieldVersions.IgnoreQueryFilters()
                .SingleAsync(v => v.FieldDefinitionId == fieldId);
            var options = await midContext
                .FieldOptions.IgnoreQueryFilters()
                .Where(o => o.FieldVersionId == version.Id)
                .ToListAsync();

            options.Should().HaveCount(3); // still physically present, not hard-deleted
            options.Single(o => o.Key == "opt-1").Status.Should().Be(FieldOptionStatus.Active);
            options.Single(o => o.Key == "opt-2").Status.Should().Be(FieldOptionStatus.Deactivated);
            options.Single(o => o.Key == "opt-3").Status.Should().Be(FieldOptionStatus.Deactivated);

            opt2IdAfterShrink = options.Single(o => o.Key == "opt-2").Id;
            opt3IdAfterShrink = options.Single(o => o.Key == "opt-3").Id;
        }

        // Handle call #2 -- a SEPARATE Handle() call, its own fresh context/
        // connection/transaction, simulating a later user edit against the
        // SAME real, committed database state. Grows the field back to 3
        // options, reintroducing the exact same positional keys (opt-1/opt-2/
        // opt-3) the still-deactivated rows above already occupy.
        await using (var growContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildUpdateHandler(growContext, currentUser);
            var command = new UpdateCustomFieldCommand(
                fieldId.ToString(),
                "Position",
                null,
                null,
                null,
                false,
                "New1\nNew2\nNew3",
                0,
                true
            );

            var result = await handler.Handle(command, CancellationToken.None);

            // No DbUpdateException from a duplicate-key insert against the real
            // (FieldVersionId, Key) unique index -- this IS the assertion.
            result.IsSuccess.Should().BeTrue();
        }

        await using var verifyContext = CreateCustomFieldsContext(null);
        var finalVersion = await verifyContext
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        var finalOptions = await verifyContext
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == finalVersion.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();

        finalOptions.Should().HaveCount(3); // still no physical duplicate/extra row
        finalOptions.Should().OnlyContain(o => o.Status == FieldOptionStatus.Active); // reactivated, not left deactivated
        finalOptions.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3");
        finalOptions.Select(o => o.LabelEn).Should().Equal("New1", "New2", "New3");

        // Same Ids as after the shrink -- proves reactivation reused the
        // existing rows (preserving any EntityFieldValue.ValueOptionId FK
        // pointing at them) instead of a delete-then-reinsert under a new Id.
        finalOptions.Single(o => o.Key == "opt-2").Id.Should().Be(opt2IdAfterShrink);
        finalOptions.Single(o => o.Key == "opt-3").Id.Should().Be(opt3IdAfterShrink);
    }

    [Fact]
    public async Task SweepOrphan_ShouldSoftDeleteFieldDefinitionTwin_ForARealSoftDeletedCustomFieldWithANonDeletedTwin()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = PlatformMaintenanceUser(tenantId);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "legacy_orphan",
            "Legacy Orphan",
            CustomFieldValueType.Text
        );

        // Simulate the narrow pre-Step-1.4 window this command exists to close:
        // the CustomField is soft-deleted directly (bypassing
        // DeleteCustomFieldCommandHandler's own twin-cascade entirely) while its
        // FieldDefinition twin is left untouched.
        await using (var deleteContext = CreateCustomFieldsContext(tenantId))
        {
            var customField = await deleteContext.CustomFields.SingleAsync(c => c.Id == fieldId);
            deleteContext.CustomFields.Remove(customField); // BaseDbContext converts this to IsDeleted=true on save
            await deleteContext.SaveChangesAsync();
        }

        await using (var midContext = CreateCustomFieldsContext(null))
        {
            var customField = await midContext
                .CustomFields.IgnoreQueryFilters()
                .SingleAsync(c => c.Id == fieldId);
            customField.IsDeleted.Should().BeTrue(); // orphan precondition: source is gone

            var twinBeforeSweep = await midContext
                .FieldDefinitions.IgnoreQueryFilters()
                .SingleAsync(d => d.Id == fieldId);
            twinBeforeSweep.IsDeleted.Should().BeFalse(); // orphan precondition: twin is still live
        }

        await using var sweepContext = CreateCustomFieldsContext(null);
        var handler = BuildSweepHandler(sweepContext, currentUser);

        var result = await handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsSweptCount.Should().Be(1);
        result.Value.TwinsSweptIds.Should().Equal(fieldId);

        await using var verifyContext = CreateCustomFieldsContext(null);
        var twin = await verifyContext
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        twin.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task RepairSync_ShouldResyncARealStaleTwin_ToMatchTheLiveCustomFieldsCurrentState()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = PlatformMaintenanceUser(tenantId);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "role",
            "Role",
            CustomFieldValueType.Select,
            options: "Old1\nOld2"
        );

        // Simulate a twin that predates Task 3's Update dual-write: the live
        // CustomField source is edited directly (bypassing
        // UpdateCustomFieldCommandHandler entirely), so the FieldDefinition/
        // FieldVersion/FieldOption twin is left exactly as Create-time minted
        // it -- stale against its own source.
        await using (var driftContext = CreateCustomFieldsContext(tenantId))
        {
            var customField = await driftContext.CustomFields.SingleAsync(c => c.Id == fieldId);
            customField.LabelEn = "Role (drifted)";
            customField.LabelAr = "دور (منحرف)";
            customField.PlaceholderEn = "Choose a role";
            customField.PlaceholderAr = "اختر دورا";
            customField.IsRequired = true;
            customField.SortOrder = 9;
            customField.IsActive = false;
            customField.Options = "New1\nNew2\nNew3"; // grows from 2 options to 3
            await driftContext.SaveChangesAsync();
        }

        await using (var preContext = CreateCustomFieldsContext(null))
        {
            var twinBeforeRepair = await preContext
                .FieldDefinitions.IgnoreQueryFilters()
                .SingleAsync(d => d.Id == fieldId);
            twinBeforeRepair.LabelEn.Should().Be("Role"); // still Create-time value -- proves the drift above never touched the twin
        }

        await using var repairContext = CreateCustomFieldsContext(null);
        var handler = BuildRepairHandler(repairContext, currentUser);

        var result = await handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(1);
        result.Value.TwinsSkippedNoTwin.Should().Be(0);
        result.Value.Failures.Should().BeEmpty();

        await using var verifyContext = CreateCustomFieldsContext(null);

        var twin = await verifyContext
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        twin.LabelEn.Should().Be("Role (drifted)");
        twin.LabelAr.Should().Be("دور (منحرف)");
        twin.IsRequired.Should().BeTrue();
        twin.SortOrder.Should().Be(9);
        twin.IsActive.Should().BeFalse();

        var version = await verifyContext
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        version.PlaceholderEn.Should().Be("Choose a role");
        version.PlaceholderAr.Should().Be("اختر دورا");

        var options = await verifyContext
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == version.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();
        options.Should().HaveCount(3);
        options.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3");
        options.Select(o => o.LabelEn).Should().Equal("New1", "New2", "New3");
        options.Should().OnlyContain(o => o.Status == FieldOptionStatus.Active);
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one field via the REAL CreateCustomFieldCommandHandler (so its
    /// FieldDefinition/FieldVersion/FieldOption twin exists exactly the way
    /// production would mint it) and returns the new field's raw Id. Same
    /// idiom as DualWriteIntegrationTests/ReadCutoverIntegrationTests' own
    /// CreateFieldAsync, extended with the optional LabelAr/PlaceholderEn/
    /// PlaceholderAr this file's Update-propagation scenario needs.
    /// </summary>
    private async Task<Guid> CreateFieldAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        string key,
        string labelEn,
        CustomFieldValueType valueType,
        string? options = null,
        string? labelAr = null,
        string? placeholderEn = null,
        string? placeholderAr = null
    )
    {
        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildCreateHandler(context, currentUser);

        var result = await handler.Handle(
            new CreateCustomFieldCommand(
                EntityTypeKey,
                key,
                labelEn,
                labelAr,
                placeholderEn,
                placeholderAr,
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

    // ------------------------------------------------------------------
    // Handler construction -- every repository + the unit of work below wraps
    // the SAME already-open DbContext passed in, so one Handle() call's writes
    // land in one real Postgres transaction (Global Constraint C4).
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

    /// <summary>
    /// Wave 2 Step 2.1 Task 9: real registry + real handlers -- same convention
    /// ReadCutoverIntegrationTests.cs/DualWriteIntegrationTests.cs already use for
    /// this exact helper. A single PassthroughLocalizer instance is fine to share
    /// across the handlers that need ILocalizer: it's stateless.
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

    private static SweepOrphanedFieldDefinitionTwinsCommandHandler BuildSweepHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new SweepOrphanedFieldDefinitionTwinsCommandHandler(
            new CustomFieldRepository(context),
            new FieldDefinitionRepository(context),
            new CustomFieldsUnitOfWork(context),
            currentUser,
            new PassthroughLocalizer()
        );
    }

    private static RepairFieldDefinitionTwinsCommandHandler BuildRepairHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new RepairFieldDefinitionTwinsCommandHandler(
            new CustomFieldRepository(context),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            BuildValueTypeHandlerRegistry(),
            currentUser,
            BuildSingleContextScopeFactory(context),
            NullLogger<RepairFieldDefinitionTwinsCommandHandler>.Instance,
            new PassthroughLocalizer()
        );
    }

    /// <summary>
    /// RepairFieldDefinitionTwinsCommandHandler's per-batch scope only needs
    /// the 3 twin repositories + the unit of work it actually resolves inside
    /// FlushBatchAsync, all backed by the SAME already-open DbContext this
    /// test controls directly -- same idiom (and same rationale) as
    /// BackfillFieldDefinitionsIntegrationTests'/DualWriteIntegrationTests'
    /// own BuildSingleContextScopeFactory helpers in this directory: no
    /// per-batch fresh-connection isolation to verify here (that is the
    /// handler's own structural property, already covered by its unit
    /// tests), just that the DATA lands correctly against real Postgres.
    /// </summary>
    private static IServiceScopeFactory BuildSingleContextScopeFactory(
        PostgreSqlCustomFieldsDbContext context
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFieldDefinitionRepository>(new FieldDefinitionRepository(context));
        services.AddSingleton<IFieldVersionRepository>(new FieldVersionRepository(context));
        services.AddSingleton<IFieldOptionRepository>(new FieldOptionRepository(context));
        services.AddSingleton<ICustomFieldsUnitOfWork>(new CustomFieldsUnitOfWork(context));
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    /// <summary>
    /// The caller the definition-editing tests run as. Grants nothing: neither
    /// CreateCustomFieldCommandHandler (IsGlobal is false in every command here) does not
    /// require this permission. UpdateCustomFieldCommandHandler checks
    /// <c>custom-fields.update</c> itself, matching the endpoint policy.
    /// </summary>
    private static FakeCurrentUser DefinitionEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("definition-dual-write-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("custom-fields.update");

    /// <summary>
    /// The elevated caller the sweep and repair tests run as. Both
    /// SweepOrphanedFieldDefinitionTwinsCommandHandler and
    /// RepairFieldDefinitionTwinsCommandHandler refuse a non-Super-User outright, so the
    /// Super User role is granted here and nowhere else in this file.
    /// </summary>
    private static FakeCurrentUser PlatformMaintenanceUser(Guid? tenantId) =>
        FakeCurrentUser
            .SuperUser()
            .WithUsername("definition-dual-write-integration-test")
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
            DefinitionEditor(tenantId)
        );
    }

    // ------------------------------------------------------------------
    // Hand-written fakes (never NSubstitute -- same convention as
    // DualWriteIntegrationTests/ReadCutoverIntegrationTests in this
    // directory) for every abstraction the handlers under test depend on.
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
    /// DualWriteIntegrationTests'/ReadCutoverIntegrationTests' own fake.</summary>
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

    /// <summary>Registers exactly the one entity type these tests need -- same
    /// shape as DualWriteIntegrationTests' own fixture.</summary>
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
    /// convention for this exact fake (GetLimitAsync returning -1). Used for
    /// CreateCustomFieldCommandHandler's own field-count-limit check only.</summary>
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
}
