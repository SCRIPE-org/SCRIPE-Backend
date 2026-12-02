using System.Reflection;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 2 Step 2.5 Task 4, Part A. TextValueTypeHandler carries TWO PRIVATE
/// switches over ValidatorKind -- <c>MaxLengthFor</c> (the per-kind length
/// cap, checked BEFORE any pattern runs) and <c>RunValidator</c> (the
/// pattern/checksum dispatch) -- that Tasks 4 through 7 must each extend in
/// lockstep. Nothing enforced that symmetry before this test existed (Task
/// 3's own report flagged it under "Concerns for the next task/reviewer":
/// this is the same defect shape this program has caught twice before -- a
/// vacuous exit gate, and an interface member silently dropped in
/// transcription).
///
/// The asymmetry is not cosmetic. A kind with a RunValidator arm but no
/// MaxLengthFor cap sends up to a 4000-character string (bounded only by the
/// pre-existing GLOBAL guard) straight at an anchored pattern, defeating the
/// entire "MaxLength before regex" guarantee S-1 requires and Task 3 exists
/// to provide.
///
/// Reflection is used deliberately, not the public Validate() entry point:
/// this test's whole job is pinning the shape of the two PRIVATE switches
/// themselves, not their externally observable behaviour (which the rest of
/// this test class, and each preset's own tests, already cover).
///
/// THE LOAD-BEARING ASSERTION is <see cref="EveryValidatorKind_KeepsTheTwoSwitchesInLockstep"/>'s
/// <c>isDispatched.Should().Be(hasCap)</c> line for every non-exempt kind --
/// it compares the two switches' ACTUAL reflected state to each other
/// directly, not to either allowlist below, so it fails even if a future
/// task forgets to update the allowlists. <see cref="NotYetShipped"/> is a
/// SEPARATE, deliberately shrinking set: every kind still in it is expected
/// to be dispatched nowhere yet. Tasks 5, 6 and 7 each delete their own
/// entries from that one set in the same commit that adds their
/// RunValidator case -- they cannot pass by leaving a kind unmentioned,
/// because <see cref="Enum.GetValues{ValidatorKind}"/> enumerates the real
/// enum every run, so a future 14th member is picked up automatically
/// instead of silently skipped.
/// </summary>
public sealed class ValidatorKindDispatchSymmetryTests
{
    private static readonly MethodInfo MaxLengthForMethod =
        typeof(TextValueTypeHandler).GetMethod(
            "MaxLengthFor",
            BindingFlags.NonPublic | BindingFlags.Static
        )
        ?? throw new InvalidOperationException(
            "TextValueTypeHandler.MaxLengthFor was not found by reflection -- has it been renamed or removed? "
                + "This symmetry test cannot do its job without it."
        );

    private static readonly MethodInfo RunValidatorMethod =
        typeof(TextValueTypeHandler).GetMethod(
            "RunValidator",
            BindingFlags.NonPublic | BindingFlags.Instance
        )
        ?? throw new InvalidOperationException(
            "TextValueTypeHandler.RunValidator was not found by reflection -- has it been renamed or removed? "
                + "This symmetry test cannot do its job without it."
        );

    /// <summary>
    /// The unique sentinel string used to detect "RunValidator fell through
    /// to the not-yet-implemented default arm" -- see
    /// <see cref="IsDispatched"/>. The default arm is the ONLY case in
    /// RunValidator's switch that reads the "customFields.unsupportedValidatorKind"
    /// key; every real preset uses its own per-kind failure key (R6), so this
    /// can never collide with a genuine preset rejection.
    /// </summary>
    private const string DefaultArmSentinel = "__PART_A_DEFAULT_ARM_SENTINEL__";

    /// <summary>
    /// Permanent, documented exemption from MaxLengthFor -- NOT a "not yet"
    /// placeholder, and it never shrinks. Task 6's five param-shape presets
    /// (NumericRange, LengthRange, OneOfList, WildcardContains,
    /// WildcardStartsWith) parse ValidatorParam directly and never run a
    /// pattern against the submitted VALUE text at all, so there is no
    /// "4000 characters hits a regex" risk for them to guard against -- they
    /// are bounded by ValidatorParam's own HasMaxLength(4000) column instead
    /// (fact sheet §4.2, ruling R1) and bypass this timed-regex harness
    /// entirely, by design.
    /// </summary>
    private static readonly HashSet<ValidatorKind> ParamShapeKinds =
    [
        ValidatorKind.NumericRange,
        ValidatorKind.LengthRange,
        ValidatorKind.OneOfList,
        ValidatorKind.WildcardContains,
        ValidatorKind.WildcardStartsWith,
    ];

    /// <summary>
    /// THE SHRINKING ALLOWLIST. Every kind in this set is expected to still
    /// fall through to RunValidator's rejecting default arm today. Tasks 5,
    /// 6 and 7 each delete their own entries in the SAME commit that adds
    /// the real RunValidator case -- leaving a shipped kind in this set fails
    /// this test (the test expects "not dispatched" and observes
    /// "dispatched"); forgetting to add a case for a kind removed from this
    /// set ALSO fails (either the direct dispatch-count check below, or the
    /// load-bearing cap/dispatch agreement check for non-exempt kinds).
    ///
    /// Task 4 removed Iban and Imei from what was, after Task 3, a
    /// 12-member set containing every kind except SwiftBic. Task 5 removed
    /// EgyptianNationalId, SaudiNationalId, EmiratiNationalId and
    /// VehiclePlate. Task 6 removed NumericRange, LengthRange, OneOfList,
    /// WildcardContains and WildcardStartsWith -- see ParamShapeKinds above
    /// for their separate, PERMANENT MaxLengthFor exemption, which does not
    /// shrink and was unaffected by that removal. Task 7 removed the final
    /// entry, PostalCode, in this same commit -- this set is now EMPTY, and
    /// stays that way: all 13 ValidatorKind members are dispatched and
    /// capped. A future 14th member must be added here FIRST (its own
    /// failing-test step) before it gets a real RunValidator case, exactly
    /// as every kind before it was.
    /// </summary>
    private static readonly HashSet<ValidatorKind> NotYetShipped = [];

    public static IEnumerable<object[]> AllValidatorKinds() =>
        Enum.GetValues<ValidatorKind>().Select(kind => new object[] { kind });

    private static int? InvokeMaxLengthFor(ValidatorKind kind) =>
        (int?)MaxLengthForMethod.Invoke(null, [kind]);

    /// <summary>
    /// True if RunValidator has a real case for this kind (whether that case
    /// then accepts or rejects the specific probe value is irrelevant here --
    /// only whether SOME case fired, as opposed to the rejecting default).
    /// The probe value "ABCDEFGH" (8 ASCII letters) is deliberately generic:
    /// it clears every per-kind length cap this table defines or is
    /// documented to define (fact sheet §4.2's narrowest is 10, for
    /// SaudiNationalId), and a correctly-written preset always shape-checks
    /// before running any checksum (the same MaxLength-then-pattern
    /// discipline the harness itself follows), so this can never throw for a
    /// well-formed preset -- consistent with
    /// TextValueTypeHandlerTests.Validate_TouchesEveryValidatorKind_WithoutThrowing's
    /// use of the exact same literal.
    /// </summary>
    private static bool IsDispatched(ValidatorKind kind)
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["customFields.unsupportedValidatorKind", Arg.Any<object>()]
            .Returns(DefaultArmSentinel);
        // Every other key is deliberately left unconfigured (NSubstitute
        // returns null for an unstubbed string-returning indexer) -- a real
        // preset's own localized message can therefore never coincidentally
        // equal the sentinel above.

        var handler = new TextValueTypeHandler(
            localizer,
            NullLogger<TextValueTypeHandler>.Instance
        );
        var definition = new CustomField { ValueType = CustomFieldValueType.Text, Key = "probe" };

        var error = (Error?)RunValidatorMethod.Invoke(handler, [kind, "ABCDEFGH", definition]);

        return error is null || error.Message != DefaultArmSentinel;
    }

    [Theory]
    [MemberData(nameof(AllValidatorKinds))]
    public void EveryValidatorKind_KeepsTheTwoSwitchesInLockstep(ValidatorKind kind)
    {
        var hasCap = InvokeMaxLengthFor(kind) is not null;
        var isDispatched = IsDispatched(kind);
        var isParamShape = ParamShapeKinds.Contains(kind);

        if (!isParamShape)
        {
            // THE LOAD-BEARING ASSERTION -- independent of NotYetShipped
            // below, and independent of ParamShapeKinds' own membership.
            // A dispatched, non-param-shape kind with no cap would send up
            // to 4000 characters at an anchored pattern (defeating S-1's
            // whole guarantee); a capped-but-undispatched kind is dead
            // weight at best. These two facts must rise TOGETHER. This is
            // what "fails when the two switches disagree" means, and it
            // catches the bug even if NotYetShipped is itself stale or
            // wrong -- exactly the scenario a hand-copied "add a case here
            // AND remember to add a case there" convention has already
            // failed twice on this program (a vacuous exit gate, and an
            // interface member silently dropped in transcription).
            isDispatched
                .Should()
                .Be(
                    hasCap,
                    $"{kind}: RunValidator dispatch ({isDispatched}) and MaxLengthFor cap ({hasCap}) must agree "
                        + "for every kind that isn't a permanently-exempt param-shape preset -- see this class's own "
                        + "doc comment"
                );
        }
        else
        {
            // The permanent exemption itself, asserted explicitly rather
            // than silently skipped -- if a future change ever DOES give a
            // param-shape kind a MaxLengthFor entry, that is worth a
            // deliberate decision (and a doc-comment update), not a quiet,
            // unnoticed drift.
            hasCap
                .Should()
                .BeFalse(
                    $"{kind} is a permanently exempt param-shape preset (Task 6) and must never define a "
                        + "MaxLengthFor cap -- it bypasses the regex/checksum harness entirely by design"
                );
        }

        // THE SHRINKING HALF: which kinds are actually expected to be live
        // today. A kind must be deleted from NotYetShipped in the SAME
        // commit that ships its RunValidator case -- leaving it in the set
        // after shipping, or removing it before shipping, both fail here.
        if (NotYetShipped.Contains(kind))
        {
            isDispatched
                .Should()
                .BeFalse(
                    $"{kind} is still listed in NotYetShipped -- if you just implemented it, delete this entry "
                        + "so the allowlist keeps shrinking instead of quietly never noticing"
                );
        }
        else
        {
            isDispatched
                .Should()
                .BeTrue(
                    $"{kind} was removed from NotYetShipped, so RunValidator must actually dispatch to a real "
                        + "case for it, not the rejecting default"
                );
        }
    }

    // Sanity/self-tests of the IsDispatched probe itself, against two known
    // control points: an already-shipped kind (Task 3's SwiftBic) and a
    // deliberately-undefined one. If these ever fail, the probe mechanism
    // itself is broken, independent of any ValidatorKind member's own
    // implementation.
    //
    // Task 7 shipped PostalCode, the last entry NotYetShipped ever held, so
    // that set is now permanently empty (see its own doc comment) -- there is
    // no longer any REAL ValidatorKind member this probe can point at for its
    // negative control. TRAP 2's out-of-range-integer case ((ValidatorKind)999,
    // the same value TextValueTypeHandlerTests.Validate_RejectsAnUnknownValidatorKind_FailingClosed
    // and CustomFieldValidatorOwnershipDriftTests.Rejects_AnUndefinedValidatorKindInteger
    // both use) still reaches RunValidator's rejecting default arm exactly the
    // same way an unshipped kind used to, so it serves as the permanent
    // negative control instead.
    [Fact]
    public void Probe_CorrectlyDetectsAnAlreadyShippedKindAsDispatched() =>
        IsDispatched(ValidatorKind.SwiftBic).Should().BeTrue();

    [Fact]
    public void Probe_CorrectlyDetectsAnUndefinedKindAsNotDispatched() =>
        IsDispatched((ValidatorKind)999).Should().BeFalse();
}
