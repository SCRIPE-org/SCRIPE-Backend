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
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
)
{
    public byte[]? RowVersion { get; set; }
}
