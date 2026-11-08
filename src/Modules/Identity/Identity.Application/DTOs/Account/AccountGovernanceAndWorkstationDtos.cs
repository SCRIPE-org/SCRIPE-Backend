namespace Identity.Application.DTOs.Account;

/// <summary>
/// Provenance lineage node explaining why an administrator holds a given PBAC permission.
/// </summary>
public sealed record PermissionProvenanceNodeDto(
    string PermissionCode,
    string DomainCategory,
    string SourceEdition,
    string SourceBranch,
    string SourceRole,
    string? DelegatedFromAdmin,
    bool IsFieldRestricted
);

/// <summary>
/// Time-bounded Acting-As delegation, succession rule, or Break-Glass elevation DTO.
/// </summary>
public sealed record AdminDelegationItemDto(
    Guid Id,
    Guid PrincipalAdminId,
    Guid DelegateAdminId,
    string DelegateDisplayName,
    string DelegationType,
    IReadOnlyList<string> GrantedScopes,
    string Justification,
    DateTime StartsAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? RevokedAtUtc,
    string Status
);

/// <summary>
/// Persona option for the "View Platform As..." PBAC simulator.
/// </summary>
public sealed record GovernancePersonaOptionDto(
    string PersonaCode,
    string Title,
    string BranchScope,
    IReadOnlyList<string> SimulatedPermissions
);

/// <summary>
/// Response for GET /api/v1/account/governance.
/// </summary>
public sealed record AccountGovernanceSliceDto(
    IReadOnlyList<string> EffectivePermissions,
    IReadOnlyList<PermissionProvenanceNodeDto> ProvenanceLineage,
    IReadOnlyList<AdminDelegationItemDto> Delegations,
    Guid? SuccessionCustodianAdminId,
    string? SuccessionCustodianName,
    IReadOnlyList<GovernancePersonaOptionDto> AvailablePersonas
);

/// <summary>
/// Request payload for POST /api/v1/account/governance.
/// </summary>
public sealed record CreateAccountGovernanceActionRequest(
    string ActionType,
    Guid? DelegateAdminId = null,
    string? DelegateDisplayName = null,
    string? DelegationType = null,
    IReadOnlyList<string>? GrantedScopes = null,
    string? Justification = null,
    DateTime? StartsAtUtc = null,
    DateTime? ExpiresAtUtc = null,
    Guid? SuccessionCustodianAdminId = null
);

/// <summary>
/// Hash-chained SOC2 tamper-evident audit entry DTO.
/// </summary>
public sealed record SovereignAuditEntryDto(
    Guid Id,
    string EventType,
    string Severity,
    DateTime TimestampUtc,
    string IpAddress,
    string CorrelationId,
    string PreviousHash,
    string ChainHash,
    string PayloadJson
);

/// <summary>
/// Response for GET /api/v1/account/activity.
/// </summary>
public sealed record AccountActivitySliceDto(
    IReadOnlyList<SovereignAuditEntryDto> Entries,
    int TotalVerifiedEntries,
    bool ChainIntegrityVerified,
    string LatestMerkleRootHash
);

/// <summary>
/// Request payload for POST /api/v1/account/activity.
/// </summary>
public sealed record CreateInspectorPassRequest(
    string InspectorOrganization,
    int ValidHours = 24
);

/// <summary>
/// Response for POST /api/v1/account/activity.
/// </summary>
public sealed record InspectorPassResponse(
    string PassToken,
    string InspectorOrganization,
    DateTime ExpiresAtUtc,
    string VerificationHash
);

/// <summary>
/// Response for GET /api/v1/account/privacy.
/// </summary>
public sealed record AccountPrivacySliceDto(
    string? EncryptedVaultCiphertext,
    bool AiTelemetryConsentEnabled,
    DateTime? LastGdprExportAtUtc,
    string RecoveryKitKeyFingerprint,
    string EncryptionAlgorithm
);

/// <summary>
/// Request payload for PUT /api/v1/account/privacy.
/// </summary>
public sealed record UpdateAccountPrivacySliceRequest(
    string? EncryptedVaultCiphertext = null,
    bool? AiTelemetryConsentEnabled = null
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}

/// <summary>
/// Response for POST /api/v1/account/privacy (GDPR / FIFA Portability Archive &amp; Recovery Kit).
/// </summary>
public sealed record PrivacyPortabilityExportResponse(
    string ArchiveId,
    DateTime GeneratedAtUtc,
    string Sha256Signature,
    string RecoverySeedPhrasePreview,
    string DownloadPayloadJson
);

/// <summary>
/// Response for GET /api/v1/account/preferences.
/// </summary>
public sealed record AccountPreferencesSliceDto(
    int SchemaVersion,
    string ThemeMode,
    string AccentHue,
    string InterfaceDensity,
    bool PrivacyBlurEnabled,
    string LaunchpadHotkeysJson,
    string SavedPresetsJson
);

/// <summary>
/// Request payload for PUT /api/v1/account/preferences.
/// </summary>
public sealed record UpdateAccountPreferencesSliceRequest(
    string? ThemeMode = null,
    string? AccentHue = null,
    string? InterfaceDensity = null,
    bool? PrivacyBlurEnabled = null,
    string? LaunchpadHotkeysJson = null,
    string? SavedPresetsJson = null
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}

/// <summary>
/// Response for GET /api/v1/account/accessibility.
/// </summary>
public sealed record AccountAccessibilitySliceDto(
    bool SunlightModeEnabled,
    string ColorBlindMode,
    bool ReducedMotionEnabled,
    string AriaVerbosity,
    int TypographyScale,
    string LanguageCode,
    string OperatingTimezone,
    string NumeralSystem,
    string CalendarSystem,
    string FirstDayOfWeek,
    string TelemetryUnitSystem
);

/// <summary>
/// Request payload for PUT /api/v1/account/accessibility.
/// </summary>
public sealed record UpdateAccountAccessibilitySliceRequest(
    bool? SunlightModeEnabled = null,
    string? ColorBlindMode = null,
    bool? ReducedMotionEnabled = null,
    string? AriaVerbosity = null,
    int? TypographyScale = null,
    string? LanguageCode = null,
    string? OperatingTimezone = null,
    string? NumeralSystem = null,
    string? CalendarSystem = null,
    string? FirstDayOfWeek = null,
    string? TelemetryUnitSystem = null
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}

/// <summary>
/// Response for GET /api/v1/account/ai-copilot.
/// </summary>
public sealed record AccountAiCopilotSliceDto(
    string AiCopilotPersonaJson,
    bool AiTelemetryConsentEnabled,
    IReadOnlyList<string> PinnedMemoryDirectives
);

/// <summary>
/// Request payload for PUT /api/v1/account/ai-copilot.
/// </summary>
public sealed record UpdateAccountAiCopilotSliceRequest(
    string AiCopilotPersonaJson,
    bool? AiTelemetryConsentEnabled = null
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}

/// <summary>
/// Response for GET /api/v1/account/notifications.
/// </summary>
public sealed record AccountNotificationsSliceDto(
    string NotificationMatrixJson
);

/// <summary>
/// Request payload for PUT /api/v1/account/notifications.
/// </summary>
public sealed record UpdateAccountNotificationsSliceRequest(
    string NotificationMatrixJson
)
{
    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = default!;
}
