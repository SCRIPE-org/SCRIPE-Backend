using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestCommon.Authorization;
using Xunit;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 3.1 Tier A Task 13 -- the ONLY automated proof, in this whole plan, that Task 3's
/// migration (the three new scalar columns plus the EntityFieldValueOption child table) is
/// real. Every other test written for LongText/Date/DateTime/MultiSelect (Tasks 5-9) runs
/// against EF InMemory and never touches an actual database, so none of them can catch a
/// migration that failed to apply, an EF mapping that doesn't match the generated DDL, or a
/// provider-specific storage cliff (Oracle's CLOB-vs-VARCHAR2 boundary, Oracle's lack of a
/// native DateOnly mapping) that only a real provider can expose. This file, against a real
/// Testcontainers-Postgres instance, proves six distinct failure modes a mocked/InMemory
/// suite structurally cannot:
///
/// 1. The three new columns (<c>ValueDateOnly</c>, <c>ValueTimeZoneId</c>, <c>ValueLongText</c>)
///    round-trip against a real database, on BOTH <see cref="CustomFieldValue"/> and
///    <see cref="EntityFieldValue"/> -- proving Task 3's migration actually applied and the EF
///    property mappings in CustomFieldValueConfiguration.cs/EntityFieldValueConfiguration.cs
///    are correct. A LongText value at exactly the 10,000-character cap exercises the
///    CLOB/text column for real, not merely a short placeholder string.
/// 2. <c>DateOnly</c> genuinely persists as a native date, not a string -- a raw SQL
///    <c>pg_typeof(...)</c> query against the live Postgres column confirms the column's
///    actual SQL type is <c>date</c>, on top of the ordinary EF round-trip. Task 3's own
///    report already states Oracle needed a bespoke value converter because Oracle has no
///    native DateOnly mapping; that converter is NOT exercised here (no Oracle engine is
///    reachable in this environment) -- see this task's own report for that standing gap.
/// 3. MultiSelect's child rows (<see cref="EntityFieldValueOption"/>) round-trip with the
///    correct SortOrder/OptionLabelSnapshot, in SELECTION order (not FieldOption's own
///    user-authored SortOrder), and the parent <see cref="EntityFieldValue"/> stays exactly
///    ONE row per (owner, definition) -- ruling R2, the retained unique index.
/// 4. MultiSelect's dual-write is byte-identical: <c>ValueText</c> on CustomFieldValue and on
///    EntityFieldValue is asserted equal via raw <c>==</c>/<c>Should().Be</c> directly (never
///    independently re-derived), matching exactly how reconciliation's own <c>scalarsMatch</c>
///    compares them.
/// 5. The four new/changed value types (LongText, Date, DateTime, MultiSelect) reject bad
///    input with a clean 422 through the REAL HTTP pipeline (the real
///    <see cref="CustomFieldValuesController.SaveValues"/> action and the real
///    <c>this.ErrorResult(result.Error)</c> / <see cref="ErrorResponse"/> mapping), never an
///    uncaught-exception 500 -- one Fact per distinct rejection reason.
/// 6. Task 9's widened reconciliation (<see cref="ReconcileEntityFieldValuesQueryHandler"/>)
///    actually fires against real drifted data: a deliberately-seeded mismatch in one of the
///    three new scalar columns, and a deliberately-seeded MultiSelect child-row drift (both a
///    missing selection and a drifted TenantId), each produce a <c>Blocked</c>
///    <see cref="DropReadinessVerdict"/> with the specific expected blocking reason present --
///    Task 9's own suite proved this with mocks/InMemory; this proves it end to end against a
///    real database.
///
/// Structural conventions match every other file in this directory: real repositories
/// wrapping a real <see cref="PostgreSqlCustomFieldsDbContext"/>, hand-written fakes (never
/// NSubstitute) for cross-cutting abstractions, and a fresh context per write/read so no
/// scenario accidentally asserts against the same in-memory change tracker it wrote through.
/// Proof 5's HTTP-pipeline scenarios reuse ValidatorKindIntegrationTests.cs' own
/// <c>RealHandlerSender</c> idiom (a hand-written <see cref="ISender"/> that forwards straight
/// into the real, Postgres-backed <see cref="SaveEntityCustomFieldValuesCommandHandler"/>) for
/// exactly the reason that file's own doc comment gives: CustomFieldValuesController is
/// [Authorize][OperationalUserOnly]-gated and TestWebApplicationFactory does not currently offer an
/// authenticated-HttpClient bypass for it, so invoking the controller action directly is what
/// exercises the real production HTTP-status-mapping code without changes to shared test
/// infrastructure outside this task's one-file ownership boundary.
///
/// DOCKER IS NOT AVAILABLE IN THIS ENVIRONMENT. This file compiles (verified via
/// `scripe build backend`) but does not and cannot run here -- `scripe test backend` filters
/// this entire project out by design (see this wave's plan, Global Constraints). Every
/// assertion below is written to run for real on the first machine that has Docker, exactly
/// like every other file in this directory; none has been weakened or hedged to accommodate
/// not running.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class NewValueTypesIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public NewValueTypesIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    // ==================================================================
    // Proofs 1 & 2: the three new scalar columns round-trip against a real database, on
    // BOTH tables, and ValueDateOnly is a genuine native date column, not a string.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldRoundTripValueLongText_NearTheTenThousandCharacterCap_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Exactly at the 10,000-character app-level cap (LongTextValueTypeHandler.Validate
        // rejects > 10,000, so this is the largest value that must still succeed) -- a
        // distinctive repeating pattern, not a single repeated character, so a truncation
        // bug would be caught by more than just a length check.
        var longValue = string.Concat(Enumerable.Repeat("0123456789", 1000));
        longValue.Length.Should().Be(10_000);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "biography",
            "Biography",
            CustomFieldValueType.LongText
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["biography"] = longValue }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueLongText.Should().Be(longValue);
        oldRow.ValueLongText!.Length.Should().Be(10_000);
        newRow.ValueLongText.Should().Be(longValue);
        newRow.ValueLongText!.Length.Should().Be(10_000);

        // Every other Value* column stays null for this row -- the "exactly one column
        // populated per row" invariant LongTextValueTypeHandler.Write documents explicitly.
        oldRow.ValueText.Should().BeNull();
        oldRow.ValueDateOnly.Should().BeNull();
        oldRow.ValueTimeZoneId.Should().BeNull();
    }

    [Fact]
    public async Task Save_ShouldRoundTripValueTimeZoneId_AndValueDate_ForDateTime_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();
        var instant = new DateTime(2026, 8, 18, 10, 30, 0, DateTimeKind.Utc);
        const string zoneId = "Africa/Cairo";

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "kickoff_at",
            "Kickoff At",
            CustomFieldValueType.DateTime
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?>
            {
                ["kickoff_at"] = new DateTimeZoneInput(instant, zoneId),
            }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueDate.Should().Be(instant);
        oldRow.ValueTimeZoneId.Should().Be(zoneId);
        newRow.ValueDate.Should().Be(instant);
        newRow.ValueTimeZoneId.Should().Be(zoneId);

        // Byte-identical on both tables -- same reasoning R5 requires for MultiSelect,
        // applied here to DateTime's own two-column pair.
        oldRow.ValueTimeZoneId.Should().Be(newRow.ValueTimeZoneId);
        oldRow.ValueDate.Should().Be(newRow.ValueDate);
    }

    [Fact]
    public async Task Save_ShouldRoundTripValueDateOnly_AsAGenuineNativeDateColumn_NotAString_OnBothTables()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // A leap-day boundary date -- distinctive enough that any hidden timezone shift or
        // off-by-one truncation would land on a different, wrong calendar date instead of
        // silently agreeing by coincidence.
        var submitted = new DateTime(2028, 2, 29, 0, 0, 0, DateTimeKind.Utc);
        var expectedDateOnly = new DateOnly(2028, 2, 29);

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "founded_on",
            "Founded On",
            CustomFieldValueType.Date
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["founded_on"] = submitted }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        // The EF round-trip: Task 6's Write() writes ValueDateOnly and explicitly nulls the
        // ValueDate residue column for a fresh write.
        oldRow.ValueDateOnly.Should().Be(expectedDateOnly);
        oldRow.ValueDate.Should().BeNull();
        newRow.ValueDateOnly.Should().Be(expectedDateOnly);
        newRow.ValueDate.Should().BeNull();

        // Proof 2's own claim, beyond what the EF round-trip above already implies: ask
        // Postgres itself what SQL type the column actually is. If Task 3's migration had
        // (incorrectly) rendered this column as text/varchar, this would report something
        // other than "date" even though the EF round-trip above could still coincidentally
        // pass for a value with no special characters.
        var oldColumnType = await GetPostgresColumnTypeAsync(
            "custom_field_values",
            "value_date_only",
            oldRow.Id
        );
        var newColumnType = await GetPostgresColumnTypeAsync(
            "entity_field_values",
            "value_date_only",
            newRow.Id
        );
        oldColumnType.Should().Be("date");
        newColumnType.Should().Be("date");
    }

    // ==================================================================
    // Proofs 3 & 4: MultiSelect's child rows round-trip in selection order, the parent stays
    // exactly one row (R2), and the dual-write ValueText is byte-identical on both tables.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldRoundTripMultiSelectChildRows_InSelectionOrder_AndKeepExactlyOneParentRow()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // FieldOption.SortOrder for these will be Red=0, Green=1, Blue=2, Yellow=3 (creation
        // order) -- the selection below is deliberately NOT that order, so a bug that read
        // FieldOption.SortOrder instead of selection order would be caught.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "favorite_colors",
            "Favorite Colors",
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue\nYellow"
        );
        var selection = new List<string> { "Blue", "Red", "Yellow" };

        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["favorite_colors"] = selection }
        );
        saveResult.IsSuccess.Should().BeTrue();

        await using var verifyContext = CreateCustomFieldsContext(null);

        // R2: exactly ONE parent EntityFieldValue row for this (owner, definition) --
        // multiplicity lives entirely in the child table, never in extra parent rows.
        var parentRows = await verifyContext
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId)
            .ToListAsync();
        parentRows.Should().ContainSingle();
        var parent = parentRows.Single();

        var childRows = await verifyContext
            .EntityFieldValueOptions.IgnoreQueryFilters()
            .Where(o => o.EntityFieldValueId == parent.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();

        childRows.Should().HaveCount(3);
        childRows.Select(c => c.SortOrder).Should().Equal(0, 1, 2);
        childRows.Select(c => c.OptionLabelSnapshot).Should().Equal("Blue", "Red", "Yellow");

        var optionIdsByLabel = await GetFieldOptionIdsByLabelAsync(fieldId);
        childRows[0].FieldOptionId.Should().Be(optionIdsByLabel["Blue"]);
        childRows[1].FieldOptionId.Should().Be(optionIdsByLabel["Red"]);
        childRows[2].FieldOptionId.Should().Be(optionIdsByLabel["Yellow"]);

        // Every child row mirrors its parent's TenantId exactly (R1) -- written from the
        // parent, never independently.
        childRows.Should().OnlyContain(c => c.TenantId == parent.TenantId);
    }

    [Fact]
    public async Task Save_ShouldWriteByteIdenticalValueText_OnBothCustomFieldValueAndEntityFieldValue_ForMultiSelect()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "skills",
            "Skills",
            CustomFieldValueType.MultiSelect,
            options: "Passing\nShooting\nDribbling"
        );
        var selection = new List<string> { "Shooting", "Passing" };

        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["skills"] = selection }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        // R5's own requirement, pinned exactly the way reconciliation's scalarsMatch checks
        // it: raw equality between the two tables' ValueText, not two independently-derived
        // strings that merely happen to look the same.
        oldRow.ValueText.Should().Be(newRow.ValueText);
        oldRow.ValueText.Should().Be("Shooting\nPassing");
    }

    // ==================================================================
    // Proof 5: the four new/changed value types reject bad input with a clean 422 through
    // the real HTTP pipeline, never an uncaught 500. One Fact per distinct rejection reason.
    // ==================================================================

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenLongTextExceedsTenThousandCharacters()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "bio_too_long",
            "Bio",
            CustomFieldValueType.LongText
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var tooLong = new string('B', 10_001);
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["bio_too_long"] = tooLong }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.MaxLength);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenDateIsUnparsable()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "signed_on",
            "Signed On",
            CustomFieldValueType.Date
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["signed_on"] = "not-a-real-date" }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenDateTimeTimeZoneIsMissing()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "match_start",
            "Match Start",
            CustomFieldValueType.DateTime
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // Instant present, zone missing -- R7's "the zone is required once any piece is
        // submitted" rule; must NOT be treated as empty (which would silently skip the
        // instant) and must NOT collapse into plain-timestamp behaviour.
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?>
            {
                ["match_start"] = new DateTimeZoneInput(
                    new DateTime(2026, 9, 1, 18, 0, 0, DateTimeKind.Utc),
                    null
                ),
            }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidTimezone);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenDateTimeTimeZoneIsNotARecognizedIanaId()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "match_start_2",
            "Match Start",
            CustomFieldValueType.DateTime
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?>
            {
                ["match_start_2"] = new DateTimeZoneInput(
                    new DateTime(2026, 9, 1, 18, 0, 0, DateTimeKind.Utc),
                    "Not/ARealZone"
                ),
            }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidTimezone);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenMultiSelectExceedsTheNineteenSelectionCeiling()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // 20 distinct, otherwise-legal option labels -- MultiSelectValueTypeHandler.Validate
        // checks the count BEFORE validating individual labels, so this proves the ceiling
        // itself fires (ErrorCodes.MaxLength), not an "invalid option" rejection.
        var allOptions = Enumerable.Range(1, 20).Select(i => $"Option{i}").ToList();
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "too_many_skills",
            "Skills",
            CustomFieldValueType.MultiSelect,
            options: string.Join('\n', allOptions)
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["too_many_skills"] = allOptions }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.MaxLength);
    }

    // ==================================================================
    // Proof 6: Task 9's widened reconciliation fires against real, deliberately-seeded
    // drift -- one new scalar column, and both of MultiSelect's new child-row checks.
    // ==================================================================

    [Fact]
    public async Task Reconcile_ShouldReportScalarMismatch_AndBlockedVerdict_WhenValueTimeZoneIdDriftsBetweenTheTwoTables()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "kickoff_at_drift",
            "Kickoff At",
            CustomFieldValueType.DateTime
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?>
            {
                ["kickoff_at_drift"] = new DateTimeZoneInput(
                    new DateTime(2026, 9, 1, 18, 0, 0, DateTimeKind.Utc),
                    "Africa/Cairo"
                ),
            }
        );
        saveResult.IsSuccess.Should().BeTrue();

        // Deliberately seed the drift: raw context manipulation, not through any handler --
        // the EntityFieldValue side's zone id diverges from the CustomFieldValue side's,
        // exactly the kind of drift Task 9's widened scalarsMatch (Gap A) exists to catch
        // and that no pre-Wave-3.1 check could ever see.
        await using (var driftContext = CreateCustomFieldsContext(null))
        {
            var target = await driftContext
                .EntityFieldValues.IgnoreQueryFilters()
                .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);
            target.ValueTimeZoneId = "Europe/London";
            await driftContext.SaveChangesAsync();
        }

        await using var reconcileContext = CreateCustomFieldsContext(null);
        var reconcileHandler = BuildReconcileHandler(reconcileContext);

        var report = await reconcileHandler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey, tenantId),
            CancellationToken.None
        );

        report.IsSuccess.Should().BeTrue();
        report.Value.ScalarMismatches.Should().Be(1);
        report.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        report.Value.BlockingReasons.Should().Contain(r => r.Contains("scalar value mismatch"));
    }

    [Fact]
    public async Task Reconcile_ShouldReportMultiSelectChildLabelMismatch_AndBlockedVerdict_WhenAChildRowIsMissingForASelectedLabel()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "positions",
            "Positions",
            CustomFieldValueType.MultiSelect,
            options: "Striker\nMidfielder\nDefender"
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?>
            {
                ["positions"] = new List<string> { "Striker", "Midfielder" },
            }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var optionIdsByLabel = await GetFieldOptionIdsByLabelAsync(fieldId);

        // Deliberately seed the drift: delete the "Midfielder" child row directly, bypassing
        // the save handler entirely -- ValueText on the source side still says
        // "Striker\nMidfielder", but the child table (the truth for a MultiSelect value, per
        // R5) now only has "Striker". RowSetParity/scalarsMatch stay green; only the new
        // child-row label check can catch this.
        await using (var driftContext = CreateCustomFieldsContext(null))
        {
            var parent = await driftContext
                .EntityFieldValues.IgnoreQueryFilters()
                .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);
            var midfielderRow = await driftContext
                .EntityFieldValueOptions.IgnoreQueryFilters()
                .SingleAsync(o =>
                    o.EntityFieldValueId == parent.Id
                    && o.FieldOptionId == optionIdsByLabel["Midfielder"]
                );
            driftContext.EntityFieldValueOptions.Remove(midfielderRow);
            await driftContext.SaveChangesAsync();
        }

        await using var reconcileContext = CreateCustomFieldsContext(null);
        var reconcileHandler = BuildReconcileHandler(reconcileContext);

        var report = await reconcileHandler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey, tenantId),
            CancellationToken.None
        );

        report.IsSuccess.Should().BeTrue();
        report.Value.MultiSelectChildLabelMismatches.Should().Be(1);
        report.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        report
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("MultiSelect child-row label mismatch"));
    }

    [Fact]
    public async Task Reconcile_ShouldReportMultiSelectChildTenantMismatch_AndBlockedVerdict_WhenAChildRowsTenantIdDriftsFromItsParent()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "roles",
            "Roles",
            CustomFieldValueType.MultiSelect,
            options: "Captain\nVice Captain"
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["roles"] = new List<string> { "Captain" } }
        );
        saveResult.IsSuccess.Should().BeTrue();

        // Deliberately seed the drift: a child row's TenantId no longer mirrors its parent's
        // -- R1's own named hazard (BaseDbContext.ApplyTenantFilters finds its filter target
        // by reflection on a property literally named "TenantId", so this is a silent
        // cross-tenant visibility bug, not merely stale data).
        await using (var driftContext = CreateCustomFieldsContext(null))
        {
            var parent = await driftContext
                .EntityFieldValues.IgnoreQueryFilters()
                .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);
            var childRow = await driftContext
                .EntityFieldValueOptions.IgnoreQueryFilters()
                .SingleAsync(o => o.EntityFieldValueId == parent.Id);
            childRow.TenantId = Guid.NewGuid();
            await driftContext.SaveChangesAsync();
        }

        await using var reconcileContext = CreateCustomFieldsContext(null);
        var reconcileHandler = BuildReconcileHandler(reconcileContext);

        var report = await reconcileHandler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey, tenantId),
            CancellationToken.None
        );

        report.IsSuccess.Should().BeTrue();
        report.Value.MultiSelectChildTenantMismatches.Should().Be(1);
        report.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        report
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("MultiSelect child-row tenant mismatch"));
    }

    // ------------------------------------------------------------------
    // Shared setup helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one field via the REAL CreateCustomFieldCommandHandler (so its
    /// FieldDefinition/FieldVersion/FieldOption twin exists exactly the way production
    /// would mint it) and returns the new field's raw Id. Same idiom as every other file in
    /// this directory's own CreateFieldAsync.
    /// </summary>
    private async Task<Guid> CreateFieldAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        string key,
        string labelEn,
        CustomFieldValueType valueType,
        string? options = null,
        bool isRequired = false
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
                isRequired,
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
    /// SaveEntityCustomFieldValuesCommandHandler, its own short-lived context -- same
    /// convention as DualWriteIntegrationTests/ValueTypeHandlerIntegrationTests' own
    /// SaveValuesAsync. Returns the raw Result so callers needing a NEGATIVE assertion can
    /// inspect it (positive-path callers assert IsSuccess themselves, same as those files).
    /// </summary>
    private async Task<Result> SaveValuesAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        Guid ownerId,
        Dictionary<string, object?> values
    )
    {
        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildSaveHandler(context, currentUser);

        return await handler.Handle(
            new SaveEntityCustomFieldValuesCommand(EntityTypeKey, ownerId.ToString(), values),
            CancellationToken.None
        );
    }

    /// <summary>
    /// Reads the dual-written (CustomFieldValue, EntityFieldValue) pair for one
    /// (field, owner) through a FRESH, cross-tenant context -- never the context a preceding
    /// SaveValuesAsync call wrote through, same fresh-context-read discipline as every other
    /// file in this directory.
    /// </summary>
    private async Task<(CustomFieldValue Old, EntityFieldValue New)> GetRawPairAsync(
        Guid fieldId,
        Guid ownerId
    )
    {
        await using var context = CreateCustomFieldsContext(null);
        var oldRow = await context
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        var newRow = await context
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);
        return (oldRow, newRow);
    }

    /// <summary>FieldOption.Id keyed by LabelEn for the (single) FieldVersion this field was created with.</summary>
    private async Task<IReadOnlyDictionary<string, Guid>> GetFieldOptionIdsByLabelAsync(
        Guid fieldId
    )
    {
        await using var context = CreateCustomFieldsContext(null);
        var version = await context
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId);
        var options = await context
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == version.Id)
            .ToListAsync();
        return options.ToDictionary(o => o.LabelEn, o => o.Id);
    }

    /// <summary>
    /// Proof 2's own claim: asks Postgres itself (not EF's belief about the mapping) what
    /// SQL type a column actually is, via a real <c>pg_typeof</c> query. Table/column names
    /// are compile-time literals owned by this file, never external input; only the row id
    /// is a genuinely dynamic value, and it is embedded as a quoted Guid literal (never
    /// attacker-controlled) rather than routed through a parameterized API whose exact
    /// overload shape (interpolated vs. raw) is not worth pinning down for a single
    /// diagnostic test query.
    /// </summary>
    private async Task<string> GetPostgresColumnTypeAsync(string table, string column, Guid rowId)
    {
        await using var context = CreateCustomFieldsContext(null);
        var sql = $"SELECT pg_typeof({column})::text FROM {table} WHERE id = '{rowId}'";
        var results = await context.Database.SqlQueryRaw<string>(sql).ToListAsync();
        return results.Single();
    }

    // ------------------------------------------------------------------
    // Controller construction -- wires the REAL CustomFieldValuesController to a
    // hand-written ISender that forwards straight into the real, Postgres-backed
    // SaveEntityCustomFieldValuesCommandHandler, so the controller's own action-method logic
    // and its ErrorResult mapping are what's actually exercised. Same idiom as
    // ValidatorKindIntegrationTests.cs' own RealHandlerSender, trimmed to the one command
    // type Proof 5 needs.
    // ------------------------------------------------------------------

    private CustomFieldValuesController BuildCustomFieldValuesController(
        Guid tenantId,
        ICurrentUser currentUser
    )
    {
        var sender = new RealHandlerSender(() => CreateCustomFieldsContext(tenantId), currentUser);
        return new CustomFieldValuesController(sender);
    }

    private sealed class RealHandlerSender : ISender
    {
        private readonly Func<PostgreSqlCustomFieldsDbContext> _contextFactory;
        private readonly ICurrentUser _currentUser;

        public RealHandlerSender(
            Func<PostgreSqlCustomFieldsDbContext> contextFactory,
            ICurrentUser currentUser
        )
        {
            _contextFactory = contextFactory;
            _currentUser = currentUser;
        }

        public async Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken
        )
        {
            switch (request)
            {
                case SaveEntityCustomFieldValuesCommand saveCommand:
                {
                    await using var context = _contextFactory();
                    var handler = BuildSaveHandler(context, _currentUser);
                    var result = await handler.Handle(saveCommand, cancellationToken);
                    return (TResponse)(object)result;
                }
                default:
                    // This fixture is deliberately scoped to exactly the one command type
                    // Proof 5 needs (SaveValues) -- anything else reaching here is a
                    // test-authoring bug, not a runtime scenario this file exercises.
                    throw new NotSupportedException(
                        $"{nameof(RealHandlerSender)} (test fixture) does not wire up {request.GetType().Name}."
                    );
            }
        }

        public Task Send(IRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException(
                $"{nameof(RealHandlerSender)} (test fixture) is not used for this overload."
            );

        public Task<object?> Send(object request, CancellationToken cancellationToken) =>
            throw new NotSupportedException(
                $"{nameof(RealHandlerSender)} (test fixture) is not used for this overload."
            );
    }

    // ------------------------------------------------------------------
    // Handler construction -- every repository + the unit of work below wraps the SAME
    // already-open DbContext passed in, so one Handle() call's writes land in one real
    // Postgres transaction (Global Constraint C4). Same convention as every other file in
    // this directory.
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
    /// Real registry + real handlers, ALL EIGHT enum members (Wave 3.1 Tasks 1-9) -- same
    /// "construct directly, no mocks" convention as every other file in this directory. A
    /// single PassthroughLocalizer instance is fine to share: it's stateless.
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
                new LongTextValueTypeHandler(localizer),
                new DateTimeValueTypeHandler(localizer),
                new MultiSelectValueTypeHandler(localizer),
            }
        );
    }

    /// <summary>
    /// The caller these tests run as. Grants exactly <c>person-profiles.update</c>, the one
    /// permission SaveEntityCustomFieldValuesCommandHandler checks.
    /// CreateCustomFieldCommandHandler needs nothing (IsGlobal is false in every command here).
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("new-value-types-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("person-profiles.update");

    /// <summary>
    /// The elevated caller the reconciliation handler is constructed with.
    /// ReconcileEntityFieldValuesQueryHandler refuses a non-Super-User outright, and it is
    /// the only thing in this file that requires the role.
    /// </summary>
    private static FakeCurrentUser PlatformMaintenanceUser(Guid? tenantId) =>
        FakeCurrentUser
            .SuperUser()
            .WithUsername("new-value-types-integration-test")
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
    // Hand-written fakes (never NSubstitute -- same convention as every other file in this
    // directory) for every abstraction the handlers under test depend on. Duplicated here
    // rather than shared, per ValueTypeHandlerIntegrationTests.cs' own documented convention.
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

    /// <summary>Trivial round-trip -- no real encryption, same shape as every other file in
    /// this directory's own fake.</summary>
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

    /// <summary>Registers exactly the one entity type these tests need -- same shape as this
    /// directory's other files' own fixture.</summary>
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
            // No-op: this fake's one entry is fixed at construction; nothing under test
            // calls Register.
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

    /// <summary>Unlimited for every tenant/feature -- matches this directory's own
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

    /// <summary>Always reports the owner record as existing -- same convention as this
    /// directory's other files' own fake of this exact name.</summary>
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
