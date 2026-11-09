using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Services;

/// <summary>
/// How much data one custom-field definition is actually carrying (Wave 6 row 6.3).
/// </summary>
/// <param name="TotalValueCount">
/// Live value rows in <c>EntityFieldValue</c>, summed across every owner entity type.
/// </param>
/// <param name="ByEntityType">
/// The same total broken down per owner entity type, largest first. Empty when the field holds no
/// values.
/// </param>
/// <param name="LegacyValueCount">
/// Live rows in the pre-Wave-1 <c>CustomFieldValue</c> table, which is still dual-written. Reported
/// SEPARATELY rather than summed into <see cref="TotalValueCount"/>: the two tables are not
/// guaranteed to agree — the reconciliation report exists because they can drift — so a summed
/// figure would match neither table and could not be verified against either.
/// </param>
/// <param name="IsPlatformOwned">
/// True when the definition itself has no tenant, i.e. it is inherited by every tenant.
/// </param>
/// <param name="IsPlatformWideScope">
/// True when the counts above span every tenant; false when they cover only the caller's own.
///
/// <para>
/// This flag is what stops a tenant-scoped number being read as a total. For a platform-owned field
/// the two differ by orders of magnitude, and a caller cannot tell which they were given from the
/// number alone.
/// </para>
/// </param>
/// <param name="AffectedTenantCount">
/// How many distinct tenants hold at least one value. Populated only when
/// <see cref="IsPlatformWideScope"/> is true — a caller-scoped probe already knows the answer is
/// "yours". A COUNT and never the ids: an impact decision needs the blast radius, not the names.
/// </param>
/// <summary>
/// Represents the FieldUsageSnapshot type.
/// </summary>
public sealed record FieldUsageSnapshot(
    int TotalValueCount,
    IReadOnlyList<FieldUsageByEntityType> ByEntityType,
    int LegacyValueCount,
    bool IsPlatformOwned,
    bool IsPlatformWideScope,
    int? AffectedTenantCount
)
{
    /// <summary>
    /// Whether deleting this definition would destroy data.
    ///
    /// <para>
    /// Both tables count. The legacy table is still dual-written, so a field with rows only there —
    /// possible for a definition created before Wave 1's twin backfill — is genuinely in use, and a
    /// gate reading only the new table would wave it through.
    /// </para>
    /// </summary>
    public bool HasValues => TotalValueCount > 0 || LegacyValueCount > 0;
}

/// <summary>
/// Counts a definition's stored values.
///
/// WHY THIS IS A SHARED SERVICE AND NOT INLINE IN EACH HANDLER
/// ----------------------------------------------------------
/// The usage page and the deletion gate must report the SAME number. If the gate counted differently
/// from the page that told the admin what they were about to destroy, the refusal message would be a
/// lie — and the admin's decision to force the delete anyway would be made on a figure nothing
/// produced. One implementation, two callers.
///
/// THE TWO METHODS ARE SEPARATE ON PURPOSE
/// ---------------------------------------
/// A <c>bool crossTenant</c> parameter can be handed a variable; two differently-named methods
/// cannot, so every platform-wide call site is greppable. Same reasoning as the two repository
/// methods underneath them.
/// </summary>
public interface IFieldUsageProbe
{
    /// <summary>
    /// Counts only what the caller's own tenant scope can see.
    ///
    /// <para>
    /// Correct for a tenant-owned definition, and correct for a tenant admin asking about a
    /// platform-owned one — "how many of MY records use this field" is a legitimate and useful
    /// question, and the answer is marked caller-scoped so it cannot be mistaken for a total.
    /// </para>
    /// </summary>
    /// <param name="field">
    /// An ALREADY-RESOLVED and already-authorized definition. This probe performs no authorization
    /// of its own; passing it a field the caller may not read would count rows they may not see.
    /// </param>
    Task<FieldUsageSnapshot> ProbeCallerScopedAsync(
        CustomField field,
        CancellationToken ct = default
    );

    /// <summary>
    /// Counts across every tenant.
    ///
    /// <para>
    /// <b>Only correct for a platform-owned definition, and only for a caller entitled to
    /// platform-wide figures.</b> A platform-owned field's values belong to tenants while the
    /// definition belongs to nobody, so a caller-scoped count of one returns roughly zero while
    /// thousands of rows exist — which is exactly how a deletion gate comes to wave through the most
    /// destructive delete the product offers.
    /// </para>
    /// </summary>
    Task<FieldUsageSnapshot> ProbePlatformWideAsync(
        CustomField field,
        CancellationToken ct = default
    );
}
