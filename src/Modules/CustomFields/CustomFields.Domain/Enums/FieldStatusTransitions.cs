namespace CustomFields.Domain.Enums;

/// <summary>
/// The forward-only lifecycle transition rule shared by FieldDefinitionStatus and
/// FieldVersionStatus, specified in prose on FieldDefinitionStatus and previously
/// enforced by nothing.
///
/// Both enums are ordered Draft(0) -> Published(1) -> Deprecated(2) -> Archived(3),
/// so the rule reduces to `to >= from`:
///
/// - Forward is allowed, including skipping (Draft -> Archived is valid: an
///   unpublished draft can be retired without ever being published).
/// - Same-state is allowed, as an idempotent no-op. This is deliberate: the
///   publish/deprecate/archive handler that will call this runs in a command path
///   where EnableRetryOnFailure is this codebase's default, so a retried
///   transition must not fail. See constraint C1 in
///   reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md.
/// - Backward is never allowed.
///
/// FieldDefinitionStatus's doc comment is authoritative where FieldVersionStatus's
/// looser "no-skipping-back" phrasing reads ambiguously against it.
///
/// This guard intentionally has no caller yet. It is the prerequisite for the
/// lifecycle handler (design spec Wave 1 step 1.6), built ahead of it so that
/// handler inherits a tested rule rather than inventing one.
/// </summary>
public static class FieldStatusTransitions
{
    public static bool CanTransition(FieldDefinitionStatus from, FieldDefinitionStatus to)
        => to >= from;

    public static bool CanTransition(FieldVersionStatus from, FieldVersionStatus to)
        => to >= from;
}
