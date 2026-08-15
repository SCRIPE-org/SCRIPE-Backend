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
    int SortOrder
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
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> ValuesByOwnerId
);
