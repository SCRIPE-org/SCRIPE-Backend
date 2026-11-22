namespace Compliance.Application.DTOs;

/// <summary>
/// Defines utility methods and parameters for the Create Regulation Request component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Update Regulation Request component within the identity, billing, or system layers.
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
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Defines utility methods and parameters for the Add Consent Purpose Request component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Update Consent Purpose Request component within the identity, billing, or system layers.
/// </summary>
public record UpdateConsentPurposeRequest(
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
)
{
    public byte[]? RowVersion { get; set; }
}
