namespace CustomFields.Application.Mapping;

/// <summary>
/// Flat FieldGroup projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class FieldGroupModel
{
    public string Id { get; set; } = string.Empty;
    public string EntityTypeKey { get; set; } = string.Empty;
    public string StableKey { get; set; } = string.Empty;
    public string LabelEn { get; set; } = string.Empty;
    public string? LabelAr { get; set; }
    public int SortOrder { get; set; }
    public bool IsGlobal { get; set; }
}
