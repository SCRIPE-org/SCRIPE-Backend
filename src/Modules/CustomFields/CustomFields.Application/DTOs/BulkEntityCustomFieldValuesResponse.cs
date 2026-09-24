using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// One active custom-field definition, shaped for a table column header --
/// deliberately thinner than EntityCustomFieldValueResponse (no IsRequired,
/// no per-row Value): those don't vary per column, only per cell.
/// </summary>
public sealed record CustomFieldColumnResponse(
    string CustomFieldId,
    string Key,
    string LabelEn,
    string? LabelAr,
    CustomFieldValueType ValueType,
    string[]? Options,
    /// <summary>Arabic option labels, positionally aligned with <c>Options</c>. See
    /// <c>EntityCustomFieldValueResponse.OptionsAr</c> for why this is a parallel array.</summary>
    string[]? OptionsAr,
    int SortOrder,
    FieldSensitivity Sensitivity = FieldSensitivity.None
);

/// <summary>
/// The table-columns shape: active definitions for an entity type (fetched
/// once, they don't vary per row) plus every requested owner's values,
/// keyed by the same (encrypted) owner id the request supplied and then by
/// each definition's machine Key. An owner id that didn't pass the
/// existence gate (deleted between the list query and this call, wrong
/// tenant, malformed) is simply absent from ValuesByOwnerId -- the caller
/// renders that row's custom-field cells as empty rather than the whole
/// bulk request failing for one bad id.
/// </summary>
public sealed record BulkEntityCustomFieldValuesResponse(
    IReadOnlyList<CustomFieldColumnResponse> Columns,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> ValuesByOwnerId,
    /// <summary>
    /// Per owner, the field keys a visibility rule hides for THAT record -- Wave 5 row 5.3, ruling
    /// R10. Absent owners have no hidden fields.
    ///
    /// A PARALLEL CHANNEL, deliberately, rather than any of the alternatives. A column exists once per
    /// result set while visibility varies per ROW, so hiding cannot be expressed by dropping a column.
    /// And expressing it as a MISSING KEY inside <c>ValuesByOwnerId</c> would overload an absence that
    /// already means two other things (no stored value, and an owner that failed the existence gate),
    /// besides breaking the invariant that every surviving definition has an entry for every owner.
    ///
    /// The hidden field's value in <c>ValuesByOwnerId</c> is null, so a client that ignores this
    /// channel renders an empty cell -- correct, just without knowing why.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<string>>? HiddenKeysByOwnerId = null
);
