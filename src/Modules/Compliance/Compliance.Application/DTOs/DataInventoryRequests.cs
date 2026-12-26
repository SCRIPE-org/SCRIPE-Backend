namespace Compliance.Application.DTOs;

/// <summary>
/// Defines utility methods and parameters for the Create Data Inventory Request component within the identity, billing, or system layers.
/// </summary>
public record CreateDataInventoryRequest(
    string ModuleName,
    string EntityName,
    string FieldName,
    string DataCategory,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
);

/// <summary>
/// Defines utility methods and parameters for the Update Data Inventory Request component within the identity, billing, or system layers.
/// </summary>
public record UpdateDataInventoryRequest(
    string ModuleName,
    string EntityName,
    string FieldName,
    string DataCategory,
    bool? IsErasable,
    bool? IsExportable,
    string LegalBasis
)
{
    // An absent description keeps the current text. An explicit null clears it.
    public string? Description
    {
        get;
        init
        {
            field = value;
            DescriptionSpecified = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool DescriptionSpecified { get; private init; }

    public byte[]? RowVersion { get; set; }
}
