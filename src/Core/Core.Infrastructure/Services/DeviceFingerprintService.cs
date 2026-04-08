using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Device fingerprint service for session trust management.
/// Creates SHA-256 hashes of client-provided device components.
///
/// Trust flow:
/// 1. Client sends fingerprint components on login
/// 2. Server hashes and checks against DeviceSession records
/// 3. If trusted → skip MFA, record activity
/// 4. If unknown → require MFA, offer to trust after success
/// </summary>
public sealed class DeviceFingerprintService : IDeviceFingerprintService
{
    private readonly ILogger<DeviceFingerprintService> _logger;

    public DeviceFingerprintService(ILogger<DeviceFingerprintService> logger)
    {
        _logger = logger;
    }

    public string GenerateHash(DeviceFingerprintComponents components)
    {
        var raw = string.Join("|",
            components.UserAgent,
            components.ScreenResolution ?? "",
            components.TimezoneOffset ?? "",
            components.BrowserLanguage ?? "",
            components.Platform ?? "",
            components.WebGlRenderer ?? "",
            components.CanvasHash ?? ""
        );

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexStringLower(hashBytes);
    }

    public Task<bool> IsTrustedDeviceAsync(Guid actorId, bool isAdmin, string fingerprintHash, CancellationToken ct = default)
    {
        // In production: query DeviceSession table
        // WHERE ActorId = actorId AND IsAdmin = isAdmin AND FingerprintHash = fingerprintHash
        //   AND Status = Active AND IsTrusted = true
        //   AND (TrustExpiresAt IS NULL OR TrustExpiresAt > UTC_NOW)
        _logger.LogDebug(
            "[DeviceFingerprint] Checking trust for actor {Actor} (admin={IsAdmin}), hash={Hash}",
            actorId, isAdmin, fingerprintHash[..8]
        );
        return Task.FromResult(false);
    }

    public Task TrustDeviceAsync(Guid actorId, bool isAdmin, Guid tenantId, DeviceFingerprintComponents components, CancellationToken ct = default)
    {
        var hash = GenerateHash(components);
        _logger.LogInformation(
            "[DeviceFingerprint] Trusting device for actor {Actor} (admin={IsAdmin}). Hash={Hash}, Device={Device}",
            actorId, isAdmin, hash[..8],
            $"{components.Platform ?? "Unknown"} / {components.UserAgent[..Math.Min(30, components.UserAgent.Length)]}"
        );
        // In production: create DeviceSession entity and persist
        return Task.CompletedTask;
    }

    public Task RevokeDeviceAsync(Guid sessionId, CancellationToken ct = default)
    {
        _logger.LogInformation("[DeviceFingerprint] Revoking device session {SessionId}", sessionId);
        // In production: set DeviceSession.Status = Revoked
        return Task.CompletedTask;
    }

    public Task RevokeAllDevicesAsync(Guid actorId, bool isAdmin, CancellationToken ct = default)
    {
        _logger.LogInformation("[DeviceFingerprint] Revoking ALL devices for actor {Actor} (admin={IsAdmin})", actorId, isAdmin);
        // In production: set all DeviceSession.Status = Revoked for matching actor
        return Task.CompletedTask;
    }

    public Task RecordActivityAsync(string fingerprintHash, string ipAddress, string? countryCode, string? city, CancellationToken ct = default)
    {
        _logger.LogDebug(
            "[DeviceFingerprint] Recording activity for device {Hash} from {Ip} ({Country}/{City})",
            fingerprintHash[..Math.Min(8, fingerprintHash.Length)], ipAddress, countryCode ?? "??", city ?? "??"
        );
        // In production: update DeviceSession.LastSeenAt, LastIpAddress, LastCountryCode, LastCity
        return Task.CompletedTask;
    }
}
