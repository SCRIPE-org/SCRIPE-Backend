namespace Compliance.Application.DTOs;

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

