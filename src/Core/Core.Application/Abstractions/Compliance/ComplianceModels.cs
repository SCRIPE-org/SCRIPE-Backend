namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Identifies whether a data subject is an admin-level user or a tenant end-user.
/// </summary>
public enum SubjectType
{
    Admin = 0,
    User = 1,
}

/// <summary>
/// A named section of exported user data contributed by a single module.
/// </summary>
public record UserDataExportSection(
    string ModuleName,
    Dictionary<string, object?> Data
);

/// <summary>
/// Result of an anonymization operation performed by a single module.
/// </summary>
public record AnonymizationResult(
    string ModuleName,
    int FieldsAnonymized,
    bool Success,
    string? Error = null
);

/// <summary>
/// Result of one module's attempt to enforce one retention category.
///
/// <para>
/// <b>Replaces a bare <c>int</c>, and the distinction it adds is the entire point.</b> A count of
/// zero used to mean two different things â€” "I handle this category and nothing was old enough" and
/// "I have no idea what this category is" â€” and the caller could not tell them apart. So a policy
/// naming a category that NO module implements recorded a successful execution having done nothing,
/// indefinitely, with no signal anywhere.
/// </para>
///
/// <para>
/// That is not hypothetical: <c>ComplianceUserDataAnonymizer</c> tested for two category strings
/// that were not <c>RetentionCategory</c> members at all, so both of its branches were unreachable,
/// and the job reported success every night.
/// </para>
/// </summary>
/// <param name="RecordsProcessed">Rows actually anonymized or deleted. Zero is a legitimate answer.</param>
/// <param name="Handled">
/// Whether this module recognises the category at all. False means "not mine", not "failed" â€” a
/// module is expected to decline categories it holds no data for.
/// </param>
/// <param name="NotHandledReason">
/// Why the category was declined, for the execution record. Required when <paramref name="Handled"/>
/// is false so an operator reading a failed execution learns something actionable.
/// </param>
/// <summary>
/// Represents the RetentionEnforcementOutcome type.
/// </summary>
public record RetentionEnforcementOutcome(
    int RecordsProcessed,
    bool Handled,
    string? NotHandledReason = null
)
{
    /// <summary>This module handles the category; this many rows were affected (possibly zero).</summary>
    public static RetentionEnforcementOutcome Processed(int recordsProcessed) =>
        new(recordsProcessed, Handled: true);

    /// <summary>
    /// This module holds no data for the category. Distinct from a failure: an exception means the
    /// enforcement broke, whereas this means there was nothing here to enforce.
    /// </summary>
    public static RetentionEnforcementOutcome NotApplicable(string reason) =>
        new(0, Handled: false, NotHandledReason: reason);
}

/// <summary>
/// Result of a data-processing restriction operation.
/// </summary>
public record RestrictionResult(
    string ModuleName,
    bool Success,
    string? Error = null
);
