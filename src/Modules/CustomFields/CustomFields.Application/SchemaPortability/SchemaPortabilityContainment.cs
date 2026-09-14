using Core.Application.Common;
using Core.Application.Localization;

namespace CustomFields.Application.SchemaPortability;

/// <summary>
/// Temporary fail-closed boundary for the legacy v1 JSON schema portability contract.
///
/// <para>
/// V1 cannot distinguish Platform-only definitions or groups from tenant-visible Global data.
/// Both its export source and one-shot import sink therefore remain unavailable until the v2
/// dry-run/apply protocol carries explicit trusted scope and atomicity guarantees.
/// </para>
/// </summary>
public static class SchemaPortabilityContainment
{
    public const string ErrorCode = "CUSTOM_FIELDS_SCHEMA_PORTABILITY_TEMPORARILY_DISABLED";
    public const string MessageKey = "customFields.schemaPortability.temporarilyDisabled";

    /// <summary>
    /// Deliberately non-constant so the quarantined v1 handler bodies remain compilable without
    /// unreachable-code warnings. This is not a feature switch and has no mutable override.
    /// </summary>
    public static bool IsTemporarilyDisabled => true;

    public static Error CreateError(ILocalizer localizer) =>
        Error.Conflict(ErrorCode, localizer[MessageKey]);
}
