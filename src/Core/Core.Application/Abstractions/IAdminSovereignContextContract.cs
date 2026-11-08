namespace Core.Application.Abstractions;

/// <summary>
/// Read-only cross-module contract for Sovereign Account Context (v3.0).
/// Allows Academy, Football, Venue, Medical, and AI Copilot modules to inspect
/// an administrator's credentials, clearances, delegation state, and telemetry preferences
/// without physical foreign-key coupling.
/// </summary>
public interface IAdminSovereignContextContract
{
    /// <summary>
    /// Verifies whether an administrator holds an active, verified coaching or safeguarding credential.
    /// </summary>
    Task<bool> HasValidCredentialAsync(Guid adminId, string credentialType, CancellationToken ct = default);

    /// <summary>
    /// Resolves the administrator's Regional, Telemetry, and AI Copilot preferences.
    /// </summary>
    Task<AdminTelemetryPreferencesDto> GetPreferencesAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Resolves any currently active Acting-As / Vacation Delegation where the specified admin is the delegatee.
    /// </summary>
    Task<AdminActiveDelegationDto?> GetActiveDelegationAsync(Guid adminId, CancellationToken ct = default);
}

/// <summary>
/// Cross-module DTO representing an administrator's Regional, Telemetry, and AI Copilot preferences.
/// </summary>
public sealed record AdminTelemetryPreferencesDto(
    Guid AdminId,
    string Timezone,
    string SpeedUnit,
    string DistanceUnit,
    string WeightUnit,
    string TemperatureUnit,
    string AiPersona,
    string TacticalFormation,
    bool PrivacyBlurEnabled
);

/// <summary>
/// Cross-module DTO representing an active Acting-As / Vacation Delegation.
/// </summary>
public sealed record AdminActiveDelegationDto(
    Guid DelegationId,
    Guid DelegatorAdminId,
    Guid DelegateeAdminId,
    string ScopesJson,
    DateTime StartsAtUtc,
    DateTime ExpiresAtUtc
);
