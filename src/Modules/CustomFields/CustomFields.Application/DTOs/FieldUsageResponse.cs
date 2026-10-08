namespace CustomFields.Application.DTOs;

/// <summary>
/// What one custom-field definition is carrying, and what deleting it would cost
/// (Wave 6 row 6.3).
/// </summary>
/// <param name="TotalValueCount">Live value rows across every owner entity type in scope.</param>
/// <param name="ByEntityType">The breakdown per owner entity type, largest first.</param>
/// <param name="LegacyValueCount">
/// Live rows in the pre-Wave-1 value table, which is still dual-written. Reported separately, not
/// summed: the two tables can drift, so a combined figure would match neither and could not be
/// checked against either.
/// </param>
/// <param name="OptionCount">Active options on the published version, for a Select-family field.</param>
/// <param name="RulesHidingThisField">
/// How many visibility rules can hide this field on some records. Explains why a field with values
/// may still appear blank on many of them.
/// </param>
/// <param name="FieldsDependingOnThisField">
/// How many OTHER fields' visibility is conditioned on this one's value.
///
/// <para>
/// This is the impact an admin will not otherwise anticipate, and it is why this count is reported
/// rather than left to be inferred: deactivating this field makes its value unresolvable, and an
/// unresolvable condition hides every field depending on it. The result is fields vanishing from a
/// form with nothing connecting it to the checkbox someone toggled.
/// </para>
/// </param>
/// <param name="IsPlatformOwned">
/// True when the definition has no tenant of its own and is therefore inherited by every tenant.
/// </param>
/// <param name="IsPlatformWideScope">
/// Whether the counts span every tenant or only the caller's own.
///
/// <para>
/// A client MUST label the numbers differently depending on this flag. For a platform-owned field
/// the caller-scoped and platform-wide totals differ by orders of magnitude, and nothing about the
/// number itself reveals which one was returned.
/// </para>
/// </param>
/// <param name="AffectedTenantCount">
/// How many distinct organisations hold at least one value. Present only when
/// <paramref name="IsPlatformWideScope"/> is true. A count, never the organisations themselves.
/// </param>
/// <param name="WouldDestroyDataOnDelete">
/// Whether deleting this definition would eventually destroy stored values.
///
/// <para>
/// Deliberately not phrased as "is in use". A delete is a SOFT delete, but the retention job purges
/// the values by database cascade once the window passes, so the honest statement is that the data
/// is destroyed â€” just not today. This is the flag a client should gate its confirmation dialog on
/// rather than re-deriving the condition from the counts, so the dialog and the server's own refusal
/// can never disagree.
/// </para>
/// </param>
/// <summary>
/// Represents the FieldUsageResponse type.
/// </summary>
public sealed record FieldUsageResponse(
    int TotalValueCount,
    IReadOnlyList<FieldUsageByEntityTypeResponse> ByEntityType,
    int LegacyValueCount,
    int OptionCount,
    int RulesHidingThisField,
    int FieldsDependingOnThisField,
    bool IsPlatformOwned,
    bool IsPlatformWideScope,
    int? AffectedTenantCount,
    bool WouldDestroyDataOnDelete
);

/// <summary>
/// Value count for one definition within one owner entity type.
/// </summary>
/// <param name="EntityTypeKey">The owner entity type, e.g. "staff".</param>
/// <param name="Count">Live value rows.</param>
/// <summary>
/// Represents the FieldUsageByEntityTypeResponse type.
/// </summary>
public sealed record FieldUsageByEntityTypeResponse(string EntityTypeKey, int Count);
