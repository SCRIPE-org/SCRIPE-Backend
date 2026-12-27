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
/// Wave 3.3 Tier B2 integration coverage -- the ONLY automated proof, in this whole wave, that
/// Task A's (<c>16d9e179</c>) and Task B's (<c>75c1f6c2</c>) four new
/// <see cref="CustomFieldValueType"/> members (<c>Currency</c>, <c>Duration</c>, <c>Time</c>,
/// <c>Color</c>) actually write, read, canonicalise and reject correctly against a REAL
/// database. Every handler-level test in <c>CurrencyValueTypeHandlerTests.cs</c>/
/// <c>DurationValueTypeHandlerTests.cs</c>/<c>TimeValueTypeHandlerTests.cs</c>/
/// <c>ColorValueTypeHandlerTests.cs</c> exercises <c>Validate</c>/<c>Write</c>/<c>Project</c> in
/// isolation with no persistence at all -- none of them can catch a mapping mismatch against the
/// new <c>ValueCurrencyCode</c> column (Task A's only DDL this wave, per the ruling document's
/// scope-check table), and none of them proves a rejection actually maps to a 422 through the
/// real HTTP pipeline rather than an unhandled 500.
///
/// Ruling document: reports/SCRIPE_CustomFields_Wave3.3_TierB2_Pre_Plan_Analysis.md. This file
/// pins:
///
/// 1. THE NEW ValueCurrencyCode COLUMN ROUND-TRIPS AGAINST A REAL DATABASE, on BOTH
///    <see cref="CustomFieldValue"/> and <see cref="EntityFieldValue"/> -- this wave's only new
///    DDL (R2), so this is the only automated proof the migration actually applied. InMemory
///    cannot prove it.
/// 2. R1 -- CURRENCY STORES A DECIMAL AMOUNT, NOT MINOR UNITS: a dedicated test reads the raw
///    persisted ValueNumber directly (never through any formatter) and asserts a submitted
///    100.50 is stored as 100.50m, not 10050m -- the storage-layer ruling that deliberately
///    overrode the design spec's minor-units guidance, pinned independently of the round-trip
///    (which would pass either way if handler and formatter merely agreed with each other).
/// 3. R2 -- CURRENCY REJECTS A HALF-BLANK PAIR: an amount with no code, and a code with no
///    amount, each fail with a clean 422 (never silently persisted, never a 500) -- R2's entire
///    justification for adding the ValueCurrencyCode column in the first place.
/// 4. R3 -- TIME PERSISTS CANONICALLY: an un-padded "9:5:0" is normalised to "09:05:00" before
///    storage, and an already-padded "09:05:00" produces the byte-identical stored string --
///    the convergence property that makes "cannot persist two ways" true by construction. A
///    separate test proves the lexical-ordering property the whole text-over-TimeOnly ruling
///    depended on: several times, saved in non-chronological order, come back in chronological
///    order under a plain SQL string ORDER BY.
/// 5. R3 -- TIME REJECTS MALFORMED INPUT: out-of-range hours (24), minutes (60), seconds (60),
///    and non-time text -- each a clean 422, never a 500.
/// 6. R4 -- DURATION STORES MINUTES AND ACCEPTS FRACTIONS: a submitted 1.5 (meaning 90 seconds)
///    is read back off the raw ValueNumber column as exactly 1.5m, and a negative duration is
///    rejected with a 422 (ErrorCodes.Range).
/// 7. R5 -- COLOR PERSISTS LOWERCASE, BOTH SHORTHAND AND FULL FORMS ARE LEGAL: an uppercase
///    submission is stored lowercase; #abc (3-digit) and #aabbcc (6-digit) both save
///    successfully as two distinct legal shapes (R5 does not unify them); a malformed hex value
///    is rejected with a 422.
/// 8. 422 NOT 500, ACROSS ALL FOUR TYPES: every rejection test below asserts the wire status
///    code via a real ObjectResult, not merely that the Result failed -- the same discipline
///    every prior wave's own integration file applies for the same stated reason (asserting
///    only the Error's Type enum would not catch a future ErrorResponse.FromError regression
///    that silently changed the Validation-&gt;422 mapping).
///
/// Structural conventions match every other file in this directory: real repositories wrapping
/// a real <see cref="PostgreSqlCustomFieldsDbContext"/>, hand-written fakes (never NSubstitute)
/// for cross-cutting abstractions, a fresh context per write/read so no scenario accidentally
/// asserts against the same in-memory change tracker it wrote through, and the
/// <c>RealHandlerSender</c> idiom ValidatorKindIntegrationTests.cs established (reused again by
/// NewValueTypesIntegrationTests.cs and EmailUrlPhonePercentRatingIntegrationTests.cs) for every
/// 422-through-the-real-pipeline proof: <see cref="CustomFieldValuesController"/> is
/// <c>[Authorize][OperationalUserOnly]</c>-gated and <c>TestWebApplicationFactory</c> does not offer an
/// authenticated-HttpClient bypass for it, so invoking the controller action directly through a
/// hand-written <see cref="ISender"/> that forwards into the real, Postgres-backed handler is
/// what exercises the real production HTTP-status-mapping code without touching shared test
/// infrastructure outside this file's own one-file ownership boundary. Positive/round-trip
/// proofs call the handler directly (same split every prior file in this directory makes) since
/// they are not asserting anything about HTTP status mapping.
///
/// DOCKER IS NOT AVAILABLE IN THIS ENVIRONMENT. This file compiles (verified via
/// `scripe build backend`) but does not and cannot run here -- `scripe test backend` filters
/// this entire project out by design. Every assertion below is written to run for real on the
/// first machine that has Docker, exactly like every other file in this directory; none has been
/// weakened or hedged to accommodate not running.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class CurrencyDurationTimeColorIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public CurrencyDurationTimeColorIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    // ==================================================================
    // Proof 1: the new ValueCurrencyCode column round-trips against a real database, on BOTH
    // tables -- this wave's only new DDL. This is the only automated proof the migration
    // actually applied; every handler-level test runs against EF InMemory and never touches a
    // real column at all.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldRoundTripCurrency_AmountAndCode_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "contract_value",
            "Contract Value",
            CustomFieldValueType.Currency
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?>
            {
                ["contract_value"] = new CurrencyInput(100.50m, "USD"),
            }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        // The amount, on the pre-existing ValueNumber column.
        oldRow.ValueNumber.Should().Be(100.50m);
        newRow.ValueNumber.Should().Be(100.50m);

        // The code, on the NEW ValueCurrencyCode column -- Task A's only DDL this wave. A
        // failure here (as opposed to a compile error) means the migration did not apply, or
        // EntityFieldValueConfiguration/CustomFieldValueConfiguration's mapping is wrong, or the
        // handler's Write/Project wiring is wrong -- InMemory cannot distinguish any of those
        // from success.
        oldRow.ValueCurrencyCode.Should().Be("USD");
        newRow.ValueCurrencyCode.Should().Be("USD");

        // Byte-identical on both tables, same discipline every dual-write scalar in this module
        // is held to.
        oldRow.ValueCurrencyCode.Should().Be(newRow.ValueCurrencyCode);
        oldRow.ValueNumber.Should().Be(newRow.ValueNumber);

        // Exactly one column-pair populated per row -- every other Value* column stays null.
        oldRow.ValueText.Should().BeNull();
        oldRow.ValueBoolean.Should().BeNull();
        oldRow.ValueDate.Should().BeNull();
    }

    // ==================================================================
    // Proof 2 (R1): Currency stores a decimal amount, NOT minor units. Pinned independently of
    // the round-trip above -- a round-trip passes either way if handler and formatter merely
    // agree with each other; this asserts the raw column directly.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldStoreCurrencyAmount_AsARawDecimal_NotAsMinorUnits()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "invoice_total",
            "Invoice Total",
            CustomFieldValueType.Currency
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?>
            {
                ["invoice_total"] = new CurrencyInput(100.50m, "USD"),
            }
        );
        saveResult.IsSuccess.Should().BeTrue();

        // Fresh context, reading the raw ValueNumber column directly -- the same discipline
        // EmailUrlPhonePercentRatingIntegrationTests.cs' own PD-2 proof uses, inlined here so
        // this test's ONE claim (100.50, never 10050) is not buried inside a more general
        // round-trip helper a future edit could weaken.
        await using var readContext = CreateCustomFieldsContext(null);
        var oldRow = await readContext
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        var newRow = await readContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);

        oldRow.ValueNumber.Should().Be(100.50m);
        oldRow.ValueNumber.Should().NotBe(10050m);
        newRow.ValueNumber.Should().Be(100.50m);
        newRow.ValueNumber.Should().NotBe(10050m);
    }

    // ==================================================================
    // Proof 3 (R2): Currency rejects a half-blank pair -- an amount with no code, and a code
    // with no amount, each a clean 422, never silently persisted and never a 500. This is R2's
    // entire justification for adding the ValueCurrencyCode column.
    // ==================================================================

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenCurrencyAmountIsPresentButCodeIsMissing()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "half_blank_amount",
            "Amount Only",
            CustomFieldValueType.Currency
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // Amount present, code missing -- NOT "empty" (IsEmpty requires BOTH pieces missing),
        // so this must reach Validate and fail there, not be silently skipped.
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?>
            {
                ["half_blank_amount"] = new CurrencyInput(250m, null),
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
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_WhenCurrencyCodeIsPresentButAmountIsMissing()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "half_blank_code",
            "Code Only",
            CustomFieldValueType.Currency
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // Code present, amount missing -- the mirror-image half-blank case.
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["half_blank_code"] = new CurrencyInput(null, "EUR") }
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

    // ==================================================================
    // Proof 4 (R3): Time persists canonically. An un-padded submission normalises to
    // zero-padded HH:mm:ss, and an already-padded submission converges on the SAME stored
    // string -- proving "cannot persist two ways" holds for real, not merely by handler-test
    // assertion. A separate test proves the lexical-ordering property text storage depended on.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldNormalizeUnpaddedTime_ToZeroPaddedCanonicalForm_OnBothTables()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "kickoff_time",
            "Kickoff Time",
            CustomFieldValueType.Time
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["kickoff_time"] = "9:5:0" }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueText.Should().Be("09:05:00");
        newRow.ValueText.Should().Be("09:05:00");
    }

    [Fact]
    public async Task Save_ShouldConvergeOnTheIdenticalStoredString_ForUnpaddedAndPaddedSubmissionsOfTheSameTime()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var unpaddedOwnerId = Guid.NewGuid();
        var paddedOwnerId = Guid.NewGuid();

        // One field, two different owners: one submits the un-padded form, the other submits
        // the already-canonical form. The convergence property is that BOTH stored strings are
        // byte-identical, regardless of how many digits the client sent.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "convergence_time",
            "Convergence Time",
            CustomFieldValueType.Time
        );

        var unpaddedSave = await SaveValuesAsync(
            tenantId,
            currentUser,
            unpaddedOwnerId,
            new Dictionary<string, object?> { ["convergence_time"] = "9:5:0" }
        );
        var paddedSave = await SaveValuesAsync(
            tenantId,
            currentUser,
            paddedOwnerId,
            new Dictionary<string, object?> { ["convergence_time"] = "09:05:00" }
        );
        unpaddedSave.IsSuccess.Should().BeTrue();
        paddedSave.IsSuccess.Should().BeTrue();

        await using var context = CreateCustomFieldsContext(null);
        var unpaddedRow = await context
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == unpaddedOwnerId);
        var paddedRow = await context
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == paddedOwnerId);

        unpaddedRow.ValueText.Should().Be("09:05:00");
        paddedRow.ValueText.Should().Be("09:05:00");
        unpaddedRow.ValueText.Should().Be(paddedRow.ValueText);
    }

    [Fact]
    public async Task Save_ShouldPreserveLexicalOrdering_ForSeveralTimeValues_UnderAPlainStringOrderBy()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);

        // Four owners, saved in a deliberately NON-chronological order -- if zero-padded
        // HH:mm:ss did not sort correctly as plain text, this ordering would come back wrong.
        // This is the property R3's own ruling relies on to justify text storage in place of a
        // real time column.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "shift_time",
            "Shift Time",
            CustomFieldValueType.Time
        );

        var lateOwner = Guid.NewGuid();
        var midnightOwner = Guid.NewGuid();
        var noonOwner = Guid.NewGuid();
        var earlyMorningOwner = Guid.NewGuid();

        (
            await SaveValuesAsync(
                tenantId,
                currentUser,
                lateOwner,
                new Dictionary<string, object?> { ["shift_time"] = "23:59:59" }
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await SaveValuesAsync(
                tenantId,
                currentUser,
                midnightOwner,
                new Dictionary<string, object?> { ["shift_time"] = "0:0:1" }
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await SaveValuesAsync(
                tenantId,
                currentUser,
                noonOwner,
                new Dictionary<string, object?> { ["shift_time"] = "12:30:00" }
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await SaveValuesAsync(
                tenantId,
                currentUser,
                earlyMorningOwner,
                new Dictionary<string, object?> { ["shift_time"] = "6:15:45" }
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        // A raw SQL ORDER BY on the plain text column -- not an in-memory LINQ OrderBy, which
        // would sort correctly regardless of what is actually stored on disk. Table/column
        // names are compile-time literals owned by this file, matching
        // NewValueTypesIntegrationTests.cs' own GetPostgresColumnTypeAsync precedent for the
        // same reasoning.
        await using var context = CreateCustomFieldsContext(null);
        var sql =
            $"SELECT value_text FROM entity_field_values WHERE field_definition_id = '{fieldId}' ORDER BY value_text ASC";
        var ordered = await context.Database.SqlQueryRaw<string>(sql).ToListAsync();

        ordered.Should().Equal("00:00:01", "06:15:45", "12:30:00", "23:59:59");
    }

    // ==================================================================
    // Proof 5 (R3): Time rejects malformed input -- out-of-range hours/minutes/seconds and
    // non-time text -- each a clean 422, never a 500.
    // ==================================================================

    [Theory]
    [InlineData("24:00:00")] // hour 24 -- one past the 0-23 range.
    [InlineData("12:60:00")] // minute 60 -- one past the 0-59 range.
    [InlineData("12:00:60")] // second 60 -- one past the 0-59 range.
    [InlineData("not-a-time")] // not the HH:mm:ss shape at all.
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_ForMalformedTimeInput(
        string malformedTime
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "malformed_time",
            "Time",
            CustomFieldValueType.Time
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["malformed_time"] = malformedTime }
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

    // ==================================================================
    // Proof 6 (R4): Duration stores minutes and accepts fractions -- 1.5 (meaning 90 seconds)
    // round-trips off the raw column as exactly 1.5m, never rounded to a whole minute. A
    // negative duration is rejected with a 422 (ErrorCodes.Range).
    // ==================================================================

    [Fact]
    public async Task Save_ShouldStoreDuration_AsMinutes_WithFractionalPrecisionPreserved()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // 1.5 minutes = 90 seconds -- the exact fractional-precision claim R4 makes: decimal
        // storage allows sub-minute precision without forcing callers to think in seconds.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "setup_buffer",
            "Setup Buffer",
            CustomFieldValueType.Duration
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["setup_buffer"] = 1.5m }
        );
        saveResult.IsSuccess.Should().BeTrue();

        // Fresh context, raw column read -- same discipline as Proof 2's Currency assertion,
        // pinning storage independent of any round-trip helper.
        await using var readContext = CreateCustomFieldsContext(null);
        var oldRow = await readContext
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        var newRow = await readContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);

        oldRow.ValueNumber.Should().Be(1.5m);
        newRow.ValueNumber.Should().Be(1.5m);
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_WhenDurationIsNegative()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "negative_duration",
            "Duration",
            CustomFieldValueType.Duration
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["negative_duration"] = -5m }
        );
        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.Range);
    }

    // ==================================================================
    // Proof 7 (R5): Color persists lowercase, and both the 3-digit shorthand and 6-digit full
    // form are legal, distinct, stored shapes. A malformed hex value is rejected with a 422.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldNormalizeUppercaseColor_ToLowercase_OnBothTables()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "brand_color",
            "Brand Color",
            CustomFieldValueType.Color
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["brand_color"] = "#AABBCC" }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueText.Should().Be("#aabbcc");
        newRow.ValueText.Should().Be("#aabbcc");
    }

    [Theory]
    [InlineData("#abc")] // 3-digit shorthand -- a legal, distinct shape (never expanded).
    [InlineData("#aabbcc")] // 6-digit full form -- a legal, distinct shape.
    public async Task Save_ShouldAcceptBothTheShorthandAndFullHexColorForms_AsTwoDistinctLegalShapes(
        string submittedColor
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "accent_color",
            "Accent Color",
            CustomFieldValueType.Color
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["accent_color"] = submittedColor }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        // Already-lowercase input round-trips verbatim -- the shorthand is NOT expanded to its
        // 6-digit equivalent (R5's own accepted scope limit).
        oldRow.ValueText.Should().Be(submittedColor);
        newRow.ValueText.Should().Be(submittedColor);
    }

    [Theory]
    [InlineData("not-a-color")] // no leading '#', not hex at all.
    [InlineData("123456")] // missing the leading '#'.
    [InlineData("#12345")] // 5 hex digits -- neither the 3-digit nor 6-digit legal length.
    [InlineData("#gggggg")] // correct length, but 'g' is not a hex digit.
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_ForMalformedHexColor(
        string malformedColor
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "malformed_color",
            "Color",
            CustomFieldValueType.Color
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["malformed_color"] = malformedColor }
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

    // ------------------------------------------------------------------
    // Shared setup helpers -- same idiom as every other file in this directory.
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates one field via the REAL CreateCustomFieldCommandHandler (so its
    /// FieldDefinition/FieldVersion/FieldOption twin exists exactly the way production would
    /// mint it) and returns the new field's raw Id.
    /// </summary>
    private async Task<Guid> CreateFieldAsync(
        Guid tenantId,
        ICurrentUser currentUser,
        string key,
        string labelEn,
        CustomFieldValueType valueType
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
                null,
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
    /// SaveEntityCustomFieldValuesCommandHandler, its own short-lived context. Returns the raw
    /// Result so callers needing a NEGATIVE assertion can inspect it (positive-path callers
    /// assert IsSuccess themselves).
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
    /// Reads the dual-written (CustomFieldValue, EntityFieldValue) pair for one (field, owner)
    /// through a FRESH, cross-tenant context -- never the context a preceding SaveValuesAsync
    /// call wrote through, same fresh-context-read discipline as every other file in this
    /// directory.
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

    // ------------------------------------------------------------------
    // Controller construction -- wires the REAL CustomFieldValuesController to a hand-written
    // ISender that forwards straight into the real, Postgres-backed
    // SaveEntityCustomFieldValuesCommandHandler, so the controller's own action-method logic and
    // its ErrorResult mapping are what's actually exercised. Same idiom as
    // ValidatorKindIntegrationTests.cs' own RealHandlerSender, trimmed to the one command type
    // this file's rejection proofs need (matching every other file in this directory's own trim).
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
                    // This fixture is deliberately scoped to exactly the one command type this
                    // file's rejection proofs need (SaveValues) -- anything else reaching here is
                    // a test-authoring bug, not a runtime scenario this file exercises.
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
    // already-open DbContext passed in, so one Handle() call's writes land in one real Postgres
    // transaction. Same convention as every other file in this directory.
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
    /// Real registry + real handlers, ALL SEVENTEEN currently-shipped enum members (Wave 2 Step
    /// 2.1 through Wave 3.3 Backend Task B) -- same "construct directly, no mocks, mirror
    /// production's DI registration order" convention as every other file in this directory. A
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
                new EmailValueTypeHandler(localizer),
                new UrlValueTypeHandler(localizer),
                new PhoneValueTypeHandler(localizer),
                new PercentValueTypeHandler(localizer),
                new RatingValueTypeHandler(localizer),
                new CurrencyValueTypeHandler(localizer),
                new DurationValueTypeHandler(localizer),
                new TimeValueTypeHandler(localizer),
                new ColorValueTypeHandler(localizer),
            }
        );
    }

    /// <summary>
    /// The caller these tests run as. Grants exactly <c>person-profiles.update</c>, the one
    /// permission SaveEntityCustomFieldValuesCommandHandler checks for this file's entity
    /// type. CreateCustomFieldCommandHandler needs nothing here because every command is
    /// built with IsGlobal false.
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("currency-duration-time-color-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("person-profiles.update");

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
    // directory) for every abstraction the handlers under test depend on. Duplicated here rather
    // than shared, per ValueTypeHandlerIntegrationTests.cs' own documented convention.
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

    /// <summary>Trivial round-trip -- no real encryption, same shape as every other file in this
    /// directory's own fake.</summary>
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
            // No-op: this fake's one entry is fixed at construction; nothing under test calls Register.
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

    /// <summary>Unlimited for every tenant/feature -- matches this directory's own convention for
    /// this exact fake (GetLimitAsync returning -1).</summary>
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
