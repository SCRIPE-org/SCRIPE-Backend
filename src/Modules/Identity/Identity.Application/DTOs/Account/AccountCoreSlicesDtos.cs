using Identity.Application.DTOs.Admin;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Checklist item for the Sovereign Account Guided Security Hardening Ring.
/// </summary>
public sealed record SecurityChecklistItemDto(
    string Key,
    string Label,
    bool Completed,
    int Weight,
    string TargetRoute
);

/// <summary>
/// Consolidated response for GET /api/v1/account/context.
/// Hydrates the persistent Telemetry HUD, Security Posture Ring, and categorized rail badges.
/// </summary>
public sealed record AccountContextResponse(
    AdminResponse Profile,
    int SecurityScore,
    IReadOnlyList<SecurityChecklistItemDto> HardeningChecklist,
    string EditionName,
    string EditionCode,
    string ContractStatus,
    DateTime ContractStartsAtUtc,
    DateTime ContractExpiresAtUtc,
    int ContractDaysRemaining,
    bool PrivacyBlurEnabled,
    string ThemeMode,
    string AccentHue,
    string InterfaceDensity,
    string OperatingTimezone,
    string TelemetryUnitSystem,
    int ActiveDelegationsCount,
    int TrustedDevicesCount,
    int PasskeysCount,
    int VerifiedCredentialsCount,
    string SupportVerificationPin,
    DateTime SupportPinExpiresAtUtc
);

/// <summary>
/// Club or branch membership summary displayed on the Executive Dossier.
/// </summary>
public sealed record AccountClubMembershipDto(
    string TenantId,
    string ClubName,
    string BranchName,
    string RoleTitle,
    string Status,
    bool IsPrimary
);

/// <summary>
/// Linked B2B2C youth athlete profile for Guardian/Family accounts.
/// </summary>
public sealed record AccountLinkedAthleteDto(
    string AthleteId,
    string FullName,
    string SquadName,
    string ShirtNumber,
    string MedicalClearanceStatus,
    string GuardianRelationship
);

/// <summary>
/// Response for GET /api/v1/account/dossier.
/// Extends all AdminResponse fields with Tactical Identity, Multi-Club Memberships, and B2B2C Linked Athletes.
/// </summary>
public sealed record AccountDossierResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? ProfileImageUrl,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes,
    IReadOnlyList<AdminRoleResponse> Roles,
    IReadOnlyList<string> Permissions,
    string? TenantId,
    string? TenantName,
    bool IsSuperAdmin,
    bool IsProtected,
    bool IsAccountActivated,
    bool MustChangePassword,
    bool IsTwoFactorEnabled,
    int? BackupCodesRemaining,
    bool IsPasswordExpired,
    int? DaysUntilPasswordExpiry,
    DateTime? PasswordLastChanged,
    IReadOnlyDictionary<string, List<string>>? RestrictedFields,
    string? StaffCode,
    string? Bio,
    string? ClubAffiliation,
    string? ActiveBranchName,
    string? EditionName,
    bool IsAvailableForOperations,
    int SecurityScore,
    string? CoachingLicensesJson,
    string? TacticalPhilosophyJson,
    string? AdminSettingsJson,
    string TacticalIdentityJson,
    IReadOnlyList<AccountClubMembershipDto> ClubMemberships,
    IReadOnlyList<AccountLinkedAthleteDto> LinkedAthletes
);

/// <summary>
/// DTO representing a coaching license, medical accreditation, or child-safeguarding clearance.
/// </summary>
public sealed record AdminCredentialItemDto(
    Guid Id,
    string Category,
    string IssuingBody,
    string CredentialTitle,
    string CertificateNumber,
    DateTime IssuedAtUtc,
    DateTime? ExpiresAtUtc,
    int? DaysUntilExpiry,
    string VerificationStatus,
    string? AttachmentUrl,
    IReadOnlyList<string> StadiumZones
);

/// <summary>
/// Response for GET /api/v1/account/credentials.
/// </summary>
public sealed record AccountCredentialsSliceDto(
    IReadOnlyList<AdminCredentialItemDto> Credentials,
    string? SigningKeyPublicPem,
    string? DigitalSealSvg,
    bool HasSigningPin,
    string PassQrPayload,
    string BloodType,
    string FederationId,
    IReadOnlyList<string> StadiumZoneClearances
);

/// <summary>
/// Request payload for POST /api/v1/account/credentials.
/// </summary>
public sealed record UpsertAccountCredentialRequest(
    string Action,
    string? Category = null,
    string? IssuingBody = null,
    string? CredentialTitle = null,
    string? CertificateNumber = null,
    DateTime? IssuedAtUtc = null,
    DateTime? ExpiresAtUtc = null,
    string? StadiumZonesJson = null,
    string? DigitalSealSvg = null,
    string? SigningPin = null
);

/// <summary>
/// Response for GET /api/v1/account/security.
/// </summary>
public sealed record AccountSecuritySliceDto(
    bool IsTwoFactorEnabled,
    int BackupCodesRemaining,
    bool TravelShieldEnabled,
    DateTime? TravelShieldExpiresAtUtc,
    IReadOnlyList<string> AllowedCidrs,
    bool HasDuressPin,
    DateTime? SudoActiveUntilUtc,
    int SecurityScore,
    int PasskeysCount,
    IReadOnlyList<SecurityChecklistItemDto> HardeningChecklist
);

/// <summary>
/// Request payload for PUT /api/v1/account/security.
/// </summary>
public sealed record UpdateAccountSecuritySliceRequest(
    bool? TravelShieldEnabled = null,
    DateTime? TravelShieldExpiresAtUtc = null,
    IReadOnlyList<string>? AllowedCidrs = null,
    string? DuressPin = null,
    string? SudoVerificationPin = null,
    string? LockdownConfirmation = null
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}

/// <summary>
/// Active session telemetry node for the Sovereign Session Radar.
/// </summary>
public sealed record AccountSessionNodeDto(
    Guid SessionId,
    string DeviceLabel,
    string BrowserOs,
    string IpAddress,
    string CityCountry,
    string IspAsn,
    double Latitude,
    double Longitude,
    bool IsCurrentSession,
    bool IsImpossibleTravelAnomaly,
    int LatencyMs,
    DateTime CreatedAtUtc,
    DateTime LastActiveAtUtc
);

/// <summary>
/// Response for GET /api/v1/account/sessions.
/// </summary>
public sealed record AccountSessionsSliceDto(
    IReadOnlyList<AccountSessionNodeDto> Sessions,
    string CoachAppPairingQrToken,
    DateTime PairingTokenExpiresAtUtc,
    bool ImpossibleTravelDetected
);

/// <summary>
/// Field hardware or wearable telemetry bridge DTO.
/// </summary>
public sealed record AdminDeviceItemDto(
    Guid Id,
    string DeviceName,
    string DeviceCategory,
    string PlatformOs,
    string HardwareFingerprint,
    int PostureScore,
    bool IsTrusted,
    DateTime? LastOfflineSyncAtUtc,
    IReadOnlyList<string> OfflinePackages
);

/// <summary>
/// Response for GET /api/v1/account/devices.
/// </summary>
public sealed record AccountDevicesSliceDto(
    IReadOnlyList<AdminDeviceItemDto> Devices,
    int PitchTabletsCount,
    int WearableBridgesCount,
    string DeadZoneVaultEncryption,
    DateTime? LastStadiumSyncAtUtc
);

/// <summary>
/// Request payload for POST /api/v1/account/devices.
/// </summary>
public sealed record UpsertAccountDeviceRequest(
    string Action,
    Guid? DeviceId = null,
    string? DeviceName = null,
    string? DeviceCategory = null,
    string? PlatformOs = null,
    string? HardwareFingerprint = null,
    string? OfflinePackagesJson = null
);
