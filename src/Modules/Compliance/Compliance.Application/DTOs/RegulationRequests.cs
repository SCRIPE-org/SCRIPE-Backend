namespace Compliance.Application.DTOs;

public record CreateRegulationRequest(
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
);

public record UpdateRegulationRequest(
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
)
{ public byte[]? RowVersion { get; set; } }

public record AddConsentPurposeRequest(
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
);

public record UpdateConsentPurposeRequest(
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
)
{ public byte[]? RowVersion { get; set; } }
