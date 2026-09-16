namespace CustomFields.Domain.Enums;

/// <summary>
/// Data-classification flag on a FieldDefinition, carried forward from the
/// design spec's Wave 1 domain model (§4.1: FieldDefinition gains "Status,
/// RowVersion, Sensitivity, IsSearchable, IsExportable"). Not yet enforced by
/// any masking, encryption, or export-exclusion logic in this wave -- this
/// is a landing column only. Enforcement (masking on read, exclusion from
/// export per capability C08) is later-wave work; adding the column now
/// avoids a second migration once that enforcement lands.
/// </summary>
public enum FieldSensitivity
{
    None = 0,
    Internal = 1,
    Confidential = 2,
    Restricted = 3,
}
