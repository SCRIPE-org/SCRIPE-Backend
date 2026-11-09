using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// The refusal messages shared by every option-set mutating handler.
///
/// <para>
/// <b>Only the message is shared; every condition stays inline in its own handler.</b> That split is
/// deliberate. Centralising the <c>if</c> would make one guard serve five write paths, and a sixth
/// path added later that simply forgot to call it would look exactly like a path that had been
/// checked. Centralising only the wording keeps five independently-failing guards while stopping the
/// same refusal from acquiring five slightly different explanations.
/// </para>
/// </summary>
internal static class OptionSetRefusals
{
    /// <summary>Entity name for <c>ILocalizer.NotFound</c>, so all five handlers say the same thing.</summary>
    public const string SetEntity = "optionSet";

    /// <summary>Entity name for an option-set version.</summary>
    public const string VersionEntity = "optionSetVersion";

    /// <summary>Entity name for the field version a binding command targets.</summary>
    public const string FieldVersionEntity = "fieldVersion";

    /// <summary>
    /// A system-managed set is not editable through this API by anyone, Super Admin included.
    ///
    /// <para>
    /// Forbidden rather than NotFound: the set is meant to be visible and bindable -- an ISO country
    /// list is useless hidden -- it just may not be edited, because editing it would put the
    /// deployment out of sync with the code that maps its keys. Hiding it would send an admin looking
    /// for a set that is plainly listed everywhere else.
    /// </para>
    /// </summary>
    public static Error SystemManaged(OptionSet set, ILocalizer l) =>
        Error.Forbidden(
            ErrorCodes.Forbidden,
            l["customFields.optionSets.systemManaged", new { key = set.StableKey }]
        );
}
