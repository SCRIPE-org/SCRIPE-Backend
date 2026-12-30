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
/// Wave 3.2 Tier B integration coverage -- the ONLY automated proof, in this whole wave,
/// that Batch 1's (<c>4fc090bd</c>) and Batch 2's (<c>f39f1e7d</c>) five new
/// <see cref="CustomFieldValueType"/> members (<c>Email</c>, <c>Url</c>, <c>Phone</c>,
/// <c>Percent</c>, <c>Rating</c>) actually write and read correctly against a REAL database.
/// Every handler-level test in <c>EmailValueTypeHandlerTests.cs</c>/<c>UrlValueTypeHandlerTests.cs</c>/
/// <c>PhoneValueTypeHandlerTests.cs</c>/<c>PercentValueTypeHandlerTests.cs</c>/
/// <c>RatingValueTypeHandlerTests.cs</c> exercises <c>Validate</c>/<c>Write</c>/<c>Project</c> in
/// isolation with no persistence at all -- none of them can catch a mapping mismatch between
/// <see cref="CustomFieldValue"/>/<see cref="EntityFieldValue"/> and the shared
/// <c>ValueText</c>/<c>ValueNumber</c> columns these five types all reuse (no new DDL this wave,
/// per the ruling document's scope-check table), and none of them proves a rejection actually
/// maps to a 422 through the real HTTP pipeline rather than an unhandled 500.
///
/// Ruling document: reports/SCRIPE_CustomFields_Wave3.2_TierB1_Pre_Plan_Analysis.md. This file
/// pins:
///
/// 1. ROUND-TRIP: all five types write and project correctly on BOTH CustomFieldValue and
///    EntityFieldValue (the dual-write, same discipline as every other file in this directory) --
///    proving the handlers, not a migration (there is none to prove here).
/// 2. R4 -- URL'S SCHEME ALLOWLIST IS CLOSED: one 422 per dangerous scheme (javascript:, data:,
///    vbscript:, file:), plus a second set of merely-disallowed-not-dangerous schemes (ftp:,
///    mailto:) proving this is an allowlist, not a denylist of four remembered strings. http://
///    and https:// both succeed, proving UrlValueTypeHandler deliberately did NOT reuse
///    WebhookUrlPolicy's HTTPS-only restriction (that would silently reject legitimate tenant
///    data -- see UrlValueTypeHandler's own class doc comment).
/// 3. PD-2 -- PERCENT STORES 0-100 VERBATIM: a dedicated test reads the raw persisted
///    ValueNumber directly (never through any formatter) and asserts a submitted 25 is stored
///    as 25m, not 0.25m -- this is the storage-layer half of PD-2; the formatting trap
///    (Intl.NumberFormat's percent style expecting a 0-1 fraction) is a frontend concern this
///    backend test cannot exercise, and PercentValueTypeHandler's own doc comment documents it
///    for whoever writes that side.
/// 4. R2 -- RATING REJECTS WHAT IT MUST: a fractional 3.5 and out-of-range 0/6 all fail with a
///    clean 422 (ErrorCodes.Range), never a 500. Zero is deliberately tested as REJECTED, not
///    "unrated" -- "unrated" is exclusively IsEmpty's job (an omitted/null/blank submission),
///    proven by a separate passing test that an explicit JSON null succeeds and is stored as a
///    genuinely empty row (ValueNumber null), distinct from the rejected 0.
/// 5. R3 -- PHONE'S ACCEPTED GAP IS REAL: a shape-valid E.164 number saves, a malformed one
///    422s, and a shape-valid-but-almost-certainly-unassigned number ("+10000000000",
///    PhoneValueTypeHandler's own class doc comment's example) is ACCEPTED -- documenting that
///    the server validates E.164 GRAMMAR only, never assignability (that is
///    SCRIPE-Frontend's PhoneInput/libphonenumber's job). This is intentional per R3 and must
///    NOT later be "fixed" into a backend phone-parsing library dependency.
/// 6. 422 NOT 500, ACROSS ALL FIVE TYPES: every rejection test below asserts the wire status
///    code via a real ObjectResult, not merely that the Result failed -- the same discipline
///    ValidatorKindIntegrationTests.cs' own doc comment states the reason for (asserting only
///    the Error's Type enum would not catch a future ErrorResponse.FromError regression that
///    silently changed the Validation-&gt;422 mapping).
///
/// Structural conventions match every other file in this directory: real repositories wrapping
/// a real <see cref="PostgreSqlCustomFieldsDbContext"/>, hand-written fakes (never NSubstitute)
/// for cross-cutting abstractions, a fresh context per write/read so no scenario accidentally
/// asserts against the same in-memory change tracker it wrote through, and the
/// <c>RealHandlerSender</c> idiom ValidatorKindIntegrationTests.cs established (reused again by
/// NewValueTypesIntegrationTests.cs) for every 422-through-the-real-pipeline proof:
/// <see cref="CustomFieldValuesController"/> is <c>[Authorize][OperationalUserOnly]</c>-gated and
/// <c>TestWebApplicationFactory</c> does not offer an authenticated-HttpClient bypass for it, so
/// invoking the controller action directly through a hand-written <see cref="ISender"/> that
/// forwards into the real, Postgres-backed handler is what exercises the real production
/// HTTP-status-mapping code without touching shared test infrastructure outside this file's own
/// one-file ownership boundary. Positive/round-trip proofs call the handler directly (same split
/// NewValueTypesIntegrationTests.cs' own Proofs 1-4 vs. Proof 5 make) since they are not
/// asserting anything about HTTP status mapping.
///
/// DOCKER IS NOT AVAILABLE IN THIS ENVIRONMENT. This file compiles (verified via
/// `scripe build backend`) but does not and cannot run here -- `scripe test backend` filters
/// this entire project out by design. Every assertion below is written to run for real on the
/// first machine that has Docker, exactly like every other file in this directory; none has been
/// weakened or hedged to accommodate not running.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class EmailUrlPhonePercentRatingIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public EmailUrlPhonePercentRatingIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    // ==================================================================
    // Proof 1: round-trip through a real database, on BOTH tables, for all five types.
    // Rejections that also exercise the round-trip on their SUCCESS branch (Url's http/https
    // Theory, Phone's shape-valid Fact) are grouped with their own proof further down instead
    // of being duplicated here.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldRoundTripEmail_PreservingExactCase_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Mixed case, deliberately: EmailValueTypeHandler.Validate stores exactly as submitted
        // after trimming -- no lowercasing (RFC 5321 local parts are case-sensitive) -- so a
        // handler that silently folded case would still look plausible unless the round-trip
        // pins the EXACT casing.
        const string submitted = "User.Name+Tag@Example.COM";

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "contact_email",
            "Contact Email",
            CustomFieldValueType.Email
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["contact_email"] = submitted }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueText.Should().Be(submitted);
        newRow.ValueText.Should().Be(submitted);

        // Exactly one column populated per row -- every other handler in this module's own
        // invariant, checked here for the newest type too.
        oldRow.ValueNumber.Should().BeNull();
        oldRow.ValueBoolean.Should().BeNull();
        oldRow.ValueDate.Should().BeNull();
    }

    [Fact]
    public async Task Save_ShouldRoundTripRating_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "satisfaction_rating",
            "Satisfaction",
            CustomFieldValueType.Rating
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["satisfaction_rating"] = 4 }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueNumber.Should().Be(4m);
        newRow.ValueNumber.Should().Be(4m);
        oldRow.ValueText.Should().BeNull();
    }

    [Fact]
    public async Task Save_ShouldRoundTripPercent_WithAFractionalValue_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // 42.5, not a whole number -- Batch 2's own decision that Percent, unlike Rating,
        // ALLOWS decimals (a completion rate/discount/score is meaningful as a fraction of a
        // percent). ValueNumber's HasPrecision(18, 6) gives six decimal places of headroom.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "completion_percent",
            "Completion",
            CustomFieldValueType.Percent
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["completion_percent"] = 42.5m }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueNumber.Should().Be(42.5m);
        newRow.ValueNumber.Should().Be(42.5m);
    }

    // ==================================================================
    // Proof 3 (PD-2): Percent stores 0-100 verbatim -- a dedicated storage-layer assertion,
    // independent of the round-trip above and independent of any future formatter, so a
    // regression that reintroduced a 0-1-fraction storage convention would be caught here even
    // if a display-layer bug happened to mask it on read.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldStorePercent_AsTheRawTypedNumber_NotAsAZeroToOneFraction()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "discount_percent",
            "Discount",
            CustomFieldValueType.Percent
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["discount_percent"] = 25 }
        );
        saveResult.IsSuccess.Should().BeTrue();

        // Fresh context, reading the raw ValueNumber column directly -- the same discipline
        // GetRawPairAsync uses, inlined here so this test's ONE claim (25, never 0.25) is not
        // buried inside a more general round-trip helper a future edit could weaken.
        await using var readContext = CreateCustomFieldsContext(null);
        var oldRow = await readContext
            .CustomFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.CustomFieldId == fieldId && v.OwnerEntityId == ownerId);
        var newRow = await readContext
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == fieldId && v.OwnerEntityId == ownerId);

        oldRow.ValueNumber.Should().Be(25m);
        oldRow.ValueNumber.Should().NotBe(0.25m);
        newRow.ValueNumber.Should().Be(25m);
        newRow.ValueNumber.Should().NotBe(0.25m);
    }

    // ==================================================================
    // Proof 2 (R4): Url's scheme allowlist is genuinely closed -- the wave's one security
    // ruling. Dangerous schemes rejected, merely-disallowed schemes ALSO rejected (proving an
    // allowlist, not a denylist of four remembered strings), and http/https both succeed
    // (proving no accidental over-restriction to HTTPS-only, unlike WebhookUrlPolicy).
    // ==================================================================

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("file:///etc/passwd")]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_ForEveryDangerousUrlScheme(
        string dangerousUrl
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Each of these parses successfully as a syntactically valid absolute URI (Uri.TryCreate
        // alone would let every one of them through) -- the ONLY thing that stops it is the
        // scheme not being in AllowedSchemes. A stored javascript:/data:/vbscript:/file: value
        // later rendered by SCRIPE-Frontend as a live <a href> would be stored XSS -- see
        // UrlValueTypeHandler's own class doc comment.
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "website_url",
            "Website",
            CustomFieldValueType.Url
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["website_url"] = dangerousUrl }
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

    [Theory]
    [InlineData("ftp://files.example.com/report.csv")]
    [InlineData("mailto:someone@example.com")]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_ForUrlSchemesThatAreMerelyNotAllowed_ProvingAnAllowlistNotADenylist(
        string notAllowedUrl
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Neither ftp: nor mailto: is dangerous in the XSS sense the four schemes above are --
        // they are rejected purely because AllowedSchemes contains exactly {http, https}. If the
        // implementation had instead hardcoded a denylist of the four remembered dangerous
        // strings, both of these would incorrectly succeed. This is what distinguishes an
        // allowlist from a denylist as a matter of observable behaviour, not just naming.
        await CreateFieldAsync(
            tenantId,
            currentUser,
            "reference_url",
            "Reference",
            CustomFieldValueType.Url
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["reference_url"] = notAllowedUrl }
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

    [Theory]
    [InlineData("http://companysite.example.com")]
    [InlineData("https://secure.example.org/path?query=value#fragment")]
    public async Task Save_ShouldSucceed_ForBothHttpAndHttpsUrlSchemes_AndRoundTripExactly(
        string allowedUrl
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Over-restricting Url to https-only (the way WebhookUrlPolicy is, deliberately, for a
        // webhook DELIVERY target) would silently reject legitimate tenant data such as a plain
        // http:// company site -- R4's stated reason UrlValueTypeHandler does NOT reuse that
        // policy. Both schemes must succeed, and the stored value must be the exact submitted
        // string (never Uri-normalized), so this also serves as Url's round-trip proof.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "company_url",
            "Company Url",
            CustomFieldValueType.Url
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["company_url"] = allowedUrl }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueText.Should().Be(allowedUrl);
        newRow.ValueText.Should().Be(allowedUrl);
    }

    // ==================================================================
    // Proof 4 (R2): Rating rejects a fractional value and out-of-range whole numbers with a
    // clean 422, never a 500 -- and 0 is proven INVALID (reaches Validate and is rejected),
    // distinct from an omitted/null submission, which is proven to succeed as genuinely empty.
    // ==================================================================

    [Theory]
    [InlineData("3.5")] // fractional -- R2's real divergence from NumberValueTypeHandler, which allows any decimal.
    [InlineData("0")] // out of range low -- and NOT "unrated": 0 was explicitly submitted, so IsEmpty(0) is false and Validate runs.
    [InlineData("6")] // out of range high -- one past MaxRating.
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_ForFractionalAndOutOfRangeRatings(
        string invalidRating
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "quality_rating",
            "Quality",
            CustomFieldValueType.Rating
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // Submitted as a string (the same shape a JSON body would deserialize a numeric-looking
        // field into if the client sent it quoted) -- RatingValueTypeHandler's own TryToDecimal
        // parses the string case via decimal.TryParse, so this exercises that branch rather than
        // only the pass-through-CLR-decimal branch the round-trip tests above use.
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["quality_rating"] = invalidRating }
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

    [Fact]
    public async Task Save_ShouldSucceed_WhenRatingIsExplicitlySubmittedAsNull_TreatedAsUnrated_DistinctFromZero()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // "Unrated" is owned exclusively by IsEmpty (R2) -- a null scalar makes IsEmpty return
        // true, so Validate is never even called, and Write persists an all-null row. This is
        // the field being explicitly present in the request body with a JSON null value, not the
        // key being omitted entirely (omission takes an earlier short-circuit in
        // SaveEntityCustomFieldValuesCommandHandler.Handle that never reaches the handler at
        // all when there's no existing row) -- null is the more informative case because it
        // actually exercises RatingValueTypeHandler.IsEmpty for real.
        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "optional_rating",
            "Optional Rating",
            CustomFieldValueType.Rating
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["optional_rating"] = null }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        // Genuinely empty -- null, never 0 -- on both tables. This is the assertion that makes
        // the contrast with the rejected-0 Theory above meaningful: an "unrated" row and a
        // "rated 0" row would be indistinguishable to any reader if this stored 0m instead.
        oldRow.ValueNumber.Should().BeNull();
        newRow.ValueNumber.Should().BeNull();
    }

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_WhenPercentIsOutOfRange()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "over_range_percent",
            "Over-Range Percent",
            CustomFieldValueType.Percent
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // 150 is well outside PD-2's own 0-100 range -- proving Percent's rejection path also
        // maps cleanly to 422 through the real pipeline, the same discipline every other type in
        // this file is held to (proof 6).
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["over_range_percent"] = 150 }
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
    // Proof 5 (R3): Phone's accepted gap is real and deliberate. A shape-valid E.164 number
    // saves, a malformed one 422s, and -- the point of this whole ruling -- a shape-valid but
    // almost-certainly-unassigned number is ACCEPTED, because the server validates E.164
    // GRAMMAR only, never assignability.
    // ==================================================================

    [Fact]
    public async Task Save_ShouldRoundTripPhone_ForAShapeValidE164Number_OnBothCustomFieldValueAndEntityFieldValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // A plausible Egyptian mobile number in E.164: leading +, first digit 2 (1-9), 12 digits
        // total -- comfortably inside the [8, 15] digit window.
        const string submitted = "+201001234567";

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "mobile_phone",
            "Mobile",
            CustomFieldValueType.Phone
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["mobile_phone"] = submitted }
        );
        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);

        oldRow.ValueText.Should().Be(submitted);
        newRow.ValueText.Should().Be(submitted);
    }

    [Theory]
    [InlineData("201001234567")] // missing the leading '+' -- not E.164 at all.
    [InlineData("+0100123456")] // first digit after '+' is '0' -- E.164 forbids that position being zero.
    [InlineData("+2010012A4567")] // a non-digit character among the digits.
    [InlineData("+2010012")] // only 7 digits after '+' -- one below the 8-digit floor.
    [InlineData("+201001234567890123")] // 18 digits after '+' -- above the 15-digit ceiling.
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_ForMalformedE164PhoneShapes(
        string malformedPhone
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "malformed_phone",
            "Phone",
            CustomFieldValueType.Phone
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["malformed_phone"] = malformedPhone }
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
    public async Task Save_ShouldAccept_AShapeValidButAlmostCertainlyUnassignedPhoneNumber_TheDeliberateR3Gap()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // "+10000000000" -- PhoneValueTypeHandler's own class doc comment's example: 11 digits,
        // first digit '1' (a legal NANP-shaped country code), otherwise all zeros. Structurally a
        // perfectly grammatical E.164 number and NOTHING else -- no real subscriber will ever be
        // assigned it. This is R3's deliberate defence-in-depth split: the SERVER validates
        // SHAPE only; SCRIPE-Frontend's PhoneInput validates ASSIGNABILITY via libphonenumber.
        // An API caller who bypasses the UI can submit exactly this and it is accepted -- a
        // data-quality limitation, not a security gap (R3's own words: "nothing downstream
        // trusts a stored Phone value to be a deliverable, reachable number, only a
        // syntactically well-formed one").
        //
        // THIS TEST PINS THE GAP ON PURPOSE. Do not "fix" this into a rejection without first
        // reopening R3 -- doing so would require adding a phone-parsing library dependency to
        // the backend, which R3 explicitly declined as a supply-chain decision deserving its own
        // review, not something to smuggle in as a bug fix.
        const string shapeValidButUnassigned = "+10000000000";

        var fieldId = await CreateFieldAsync(
            tenantId,
            currentUser,
            "unassigned_phone",
            "Phone",
            CustomFieldValueType.Phone
        );
        var saveResult = await SaveValuesAsync(
            tenantId,
            currentUser,
            ownerId,
            new Dictionary<string, object?> { ["unassigned_phone"] = shapeValidButUnassigned }
        );

        saveResult.IsSuccess.Should().BeTrue();

        var (oldRow, newRow) = await GetRawPairAsync(fieldId, ownerId);
        oldRow.ValueText.Should().Be(shapeValidButUnassigned);
        newRow.ValueText.Should().Be(shapeValidButUnassigned);
    }

    // ==================================================================
    // Email negative path -- rounds out proof 6 (422 not 500 across the board) for the one type
    // not otherwise exercised on a rejection path above. Also pins R1's display-name-wrapper
    // rejection: MailAddress parses "Name &lt;addr&gt;" successfully, but a plain Email field has
    // no concept of a display name, so EmailValueTypeHandler rejects it via its own
    // parsed.Address == candidate check.
    // ==================================================================

    [Theory]
    [InlineData("not-an-email-at-all")]
    [InlineData("Display Name <valid@example.com>")]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_ForMalformedOrDisplayNameWrappedEmails(
        string invalidEmail
    )
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        await CreateFieldAsync(
            tenantId,
            currentUser,
            "invalid_email",
            "Email",
            CustomFieldValueType.Email
        );
        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["invalid_email"] = invalidEmail }
        );
        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidEmail);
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
        CustomFieldValueType valueType,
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
    // this file's rejection proofs need (matching NewValueTypesIntegrationTests.cs' own trim).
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
    /// Real registry + real handlers, ALL THIRTEEN currently-shipped enum members (Wave 2 Step
    /// 2.1 through Wave 3.2 Tier B Batch 2) -- same "construct directly, no mocks, mirror
    /// production's DI registration" convention as every other file in this directory. A single
    /// PassthroughLocalizer instance is fine to share: it's stateless.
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
            .WithUsername("email-url-phone-percent-rating-integration-test")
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
