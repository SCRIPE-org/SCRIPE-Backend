namespace CustomFields.Application.DTOs;

/// <summary>
/// Full-replace body for saving a record's custom-field values, keyed by each
/// definition's machine Key. A key present in the request with the definition's
/// PUT scalar; a key absent from the request clears that definition's stored
/// value for this record. An unrecognized key is rejected, not silently ignored.
/// </summary>
public sealed record SaveCustomFieldValuesRequest(
    Dictionary<string, object?>? Values
);
