namespace CustomFields.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Domain.Entities.FieldGroup"/> records.
/// Inherits directly from System.Object per AFM001 invariants.
/// </summary>
public sealed class FieldGroupDto
{
    public string Id { get; set; } = string.Empty;
    public string EntityTypeKey { get; set; } = string.Empty;
    public string StableKey { get; set; } = string.Empty;
    public string LabelEn { get; set; } = string.Empty;
    public string? LabelAr { get; set; }
    public int SortOrder { get; set; }
    public bool IsGlobal { get; set; }
}
