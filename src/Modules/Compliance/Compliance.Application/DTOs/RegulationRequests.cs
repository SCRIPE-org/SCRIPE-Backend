namespace Compliance.Application.DTOs;

/// <summary>
/// Data transfer object representing a create regulation request.
/// </summary>
public record CreateRegulationRequest(
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
);

/// <summary>
/// Data transfer object representing a update regulation request.
/// </summary>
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

/// <summary>
/// Data transfer object representing a add consent purpose request.
/// </summary>
public record AddConsentPurposeRequest(
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
);

/// <summary>
/// Data transfer object representing a update consent purpose request.
/// </summary>
public record UpdateConsentPurposeRequest(
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
)
{ public byte[]? RowVersion { get; set; } }
