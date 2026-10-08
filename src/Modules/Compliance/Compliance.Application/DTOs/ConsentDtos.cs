using Compliance.Domain.Enums;

namespace Compliance.Application.DTOs;

/// <summary>
/// Response model representing a regulatory profile (such as GDPR, CCPA, PDPL)
/// and its associated consent purposes.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the regulation profile.</param>
/// <param name="Code">Standard regulation code (e.g., GDPR, CCPA).</param>
/// <param name="Name">Display name of the regulation profile.</param>
/// <param name="Jurisdiction">Geographic or legal jurisdiction covered.</param>
/// <param name="DsrDeadlineDays">Statutory deadline in days to fulfill data subject requests.</param>
/// <param name="ReferenceUrl">External URL to the official regulation text.</param>
/// <param name="IsActive">Whether the regulation profile is currently active.</param>
/// <param name="Purposes">List of consent purposes defined under this regulation profile.</param>
/// <summary>
/// Represents the RegulationProfileResponse type.
/// </summary>
public record RegulationProfileResponse(
    string Id,
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? ReferenceUrl,
    bool IsActive,
    List<ConsentPurposeResponse> Purposes
);

/// <summary>
/// Response model representing an individual consent purpose under a regulation profile.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the consent purpose.</param>
/// <param name="Key">Unique programmatic key identifying the purpose.</param>
/// <param name="Name">Display name in English.</param>
/// <param name="NameAr">Optional display name in Arabic.</param>
/// <param name="Description">Detailed description of data processing under this purpose.</param>
/// <param name="LegalBasis">Applicable legal basis (e.g., Consent, LegitimateInterest, ContractualNecessity).</param>
/// <param name="IsRequired">Whether consent for this purpose is mandatory to use the service.</param>
/// <param name="SortOrder">Presentation order in consent capture forms.</param>
/// <summary>
/// Represents the ConsentPurposeResponse type.
/// </summary>
public record ConsentPurposeResponse(
    string Id,
    string Key,
    string Name,
    string? NameAr,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
);

/// <summary>
/// Request model for recording a data subject consent action.
/// </summary>
/// <param name="PurposeId">Encrypted unique identifier of the consent purpose.</param>
/// <param name="Action">Consent action taken (Granted or Withdrawn).</param>
/// <param name="ConsentVersion">Version string of the terms or policy accepted.</param>
/// <param name="IpAddress">Client IP address at the time of recording.</param>
/// <param name="UserAgent">Client user agent string at the time of recording.</param>
/// <param name="CollectionMethod">Channel or UI through which consent was gathered (e.g., settings, banner).</param>
/// <summary>
/// Represents the RecordConsentRequest type.
/// </summary>
public record RecordConsentRequest(
    string PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod = "settings"
);

/// <summary>
/// Response model representing the current consent status of a data subject for a given purpose.
/// </summary>
/// <param name="PurposeId">Encrypted unique identifier of the consent purpose.</param>
/// <param name="PurposeKey">Unique programmatic key of the purpose.</param>
/// <param name="PurposeName">Display name of the consent purpose.</param>
/// <param name="CurrentAction">Current active consent action (Granted or Withdrawn).</param>
/// <param name="RequiresReConsent">Whether terms updated and re-consent is required.</param>
/// <param name="LastUpdatedAt">Timestamp of the most recent consent action.</param>
/// <summary>
/// Represents the ConsentStatusResponse type.
/// </summary>
public record ConsentStatusResponse(
    string PurposeId,
    string PurposeKey,
    string PurposeName,
    ConsentAction CurrentAction,
    bool RequiresReConsent,
    DateTime LastUpdatedAt
);

/// <summary>
/// Aggregated analytics metrics for tenant consent compliance.
/// </summary>
/// <param name="OptInRates">Mapping of purpose key to opt-in percentage rate.</param>
/// <param name="TotalSubjects">Total count of distinct data subjects tracked.</param>
/// <param name="SubjectsRequiringReConsent">Count of data subjects needing re-consent.</param>
/// <param name="GeneratedAt">Timestamp when the analytics snapshot was generated.</param>
/// <summary>
/// Represents the ConsentAnalyticsResponse type.
/// </summary>
public record ConsentAnalyticsResponse(
    Dictionary<string, double> OptInRates,
    int TotalSubjects,
    int SubjectsRequiringReConsent,
    DateTime GeneratedAt
);
