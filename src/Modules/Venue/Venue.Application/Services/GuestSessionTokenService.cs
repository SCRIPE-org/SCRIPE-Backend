using Core.Application.Abstractions;

namespace Venue.Application.Services;

/// <summary>
/// Parsed session claims extracted from an authenticated guest session token.
/// </summary>
public sealed record GuestSessionData(
    Guid GuestAccessId,
    Guid TenantId,
    Guid ReservationId,
    DateTime ExpiresAtUtc
);

/// <summary>
/// Sovereign service for generating and validating cryptographically authenticated,
/// tamper-proof short-lived guest sessions using AES-GCM encryption.
/// </summary>
public sealed class GuestSessionTokenService
{
    private const string PayloadPrefix = "SCR_GUEST_V1|";
    private readonly IIdEncryptionService _idEncryption;

    public GuestSessionTokenService(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Issues an encrypted, tamper-proof session token for a validated guest access grant.
    /// </summary>
    public string CreateSessionToken(
        Guid guestAccessId,
        Guid tenantId,
        Guid reservationId,
        DateTime expiresAtUtc
    )
    {
        var raw =
            $"{PayloadPrefix}{guestAccessId:D}|{tenantId:D}|{reservationId:D}|{expiresAtUtc:O}";
        return _idEncryption.EncryptString(raw);
    }

    /// <summary>
    /// Validates an incoming guest session token. Returns parsed session claims if valid and unexpired;
    /// otherwise returns null fail-closed.
    /// </summary>
    public GuestSessionData? TryValidateSessionToken(string? token, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        try
        {
            var raw = _idEncryption.DecryptString(token);
            if (!raw.StartsWith(PayloadPrefix, StringComparison.Ordinal))
                return null;

            var parts = raw[PayloadPrefix.Length..].Split('|');
            if (parts.Length != 4)
                return null;

            if (
                !Guid.TryParse(parts[0], out var guestAccessId)
                || !Guid.TryParse(parts[1], out var tenantId)
                || !Guid.TryParse(parts[2], out var reservationId)
                || !DateTime.TryParse(
                    parts[3],
                    null,
                    System.Globalization.DateTimeStyles.RoundtripKind,
                    out var expiresAtUtc
                )
            )
            {
                return null;
            }

            if (expiresAtUtc <= utcNow)
                return null;

            return new GuestSessionData(guestAccessId, tenantId, reservationId, expiresAtUtc);
        }
        catch
        {
            return null;
        }
    }
}
