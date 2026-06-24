namespace Compliance.Application.DTOs;

/// <summary>
/// Data transfer object representing a create data inventory request.
/// </summary>
public record CreateDataInventoryRequest(
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
);

/// <summary>
/// Data transfer object representing a update data inventory request.
/// </summary>
public record UpdateDataInventoryRequest(
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
)
{ public byte[]? RowVersion { get; set; } }

