using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Session-bound cryptographic token validation and HMAC-SHA256 signature verification for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    /// <inheritdoc />
    public async Task<SudoValidationOutcome> ValidateCurrentSessionElevationAsync(
        Guid adminId,
        string? explicitToken = null,
        CancellationToken ct = default
    )
    {
        var sessionHash = ResolveCurrentSessionHash();
        if (string.IsNullOrEmpty(sessionHash))
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SessionContextMissing",
                FailureMessage: "Active authenticated session claim ('sid' or 'jti') is required to verify Sudo elevation.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        var rawToken = ResolvePresentedSudoToken(explicitToken);

        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SudoRequired",
                FailureMessage: "Cryptographic X-Sudo-Token or step-up verification ticket is required for this protected operation.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        if (!TryVerifyTokenSignature(rawToken, out var tokenPayload) || tokenPayload is null)
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SudoTokenInvalid",
                FailureMessage: "Provided Sudo ticket failed cryptographic signature verification.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        var now = DateTime.UtcNow;
        if (tokenPayload.ExpiresAtUtc <= now)
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SudoExpired",
                FailureMessage: "Sudo elevation ticket has expired. Re-verify to continue.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        if (
            tokenPayload.AdminId != adminId
            || !string.Equals(tokenPayload.SessionHash, sessionHash, StringComparison.Ordinal)
        )
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SudoSessionMismatch",
                FailureMessage: "Sudo ticket is bound to a different administrator or authentication session.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        var cachedRecord = await GetTicketRecordByJtiAsync(tokenPayload.TicketJti, ct);
        var activeSessionJti = await _distributedCache.GetStringAsync(
            BuildSessionKey(adminId, sessionHash),
            ct
        );

        if (
            cachedRecord is null
            || !string.Equals(activeSessionJti, tokenPayload.TicketJti, StringComparison.Ordinal)
            || cachedRecord.AdminId != adminId
            || !string.Equals(cachedRecord.SessionHash, sessionHash, StringComparison.Ordinal)
            || !string.Equals(
                cachedRecord.TokenSha256,
                ComputeSha256Hex(rawToken),
                StringComparison.Ordinal
            )
            || cachedRecord.ExpiresAtUtc <= now
        )
        {
            return new SudoValidationOutcome(
                IsValid: false,
                FailureCode: "Identity.SudoRevokedOrExpired",
                FailureMessage: "Sudo ticket is no longer active in distributed session state.",
                MethodUsed: null,
                ExpiresAtUtc: null
            );
        }

        var downgradeOutcome = await ValidateCachedMethodAgainstCurrentPolicyAsync(
            adminId,
            sessionHash,
            tokenPayload.TicketJti,
            cachedRecord.MethodUsed,
            ct
        );
        if (downgradeOutcome is not null)
        {
            return downgradeOutcome;
        }

        return new SudoValidationOutcome(
            IsValid: true,
            FailureCode: null,
            FailureMessage: null,
            MethodUsed: cachedRecord.MethodUsed,
            ExpiresAtUtc: cachedRecord.ExpiresAtUtc
        );
    }

    private string? ResolvePresentedSudoToken(string? explicitToken)
    {
        // Anti-downgrade / anti-bypass precedence: when an explicit command token or X-Sudo-Token
        // HTTP header is present (including empty or forged values), validate ONLY that source and
        // fail closed without falling back to the scripe_sudo_token cookie.
        if (explicitToken is not null)
        {
            return explicitToken.Trim();
        }

        var httpRequest = _httpContextAccessor?.HttpContext?.Request;
        if (
            httpRequest is not null
            && httpRequest.Headers.TryGetValue(SudoHeaderName, out var headerValues)
            && headerValues.Count > 0
        )
        {
            return headerValues.FirstOrDefault()?.Trim();
        }

        if (
            httpRequest is not null
            && httpRequest.Cookies.TryGetValue(SudoCookieName, out var cookieToken)
            && !string.IsNullOrWhiteSpace(cookieToken)
        )
        {
            return cookieToken.Trim();
        }

        return null;
    }

    private string? ResolveCurrentSessionHash()
    {
        var principal = _httpContextAccessor?.HttpContext?.User;
        string? sessionId = FirstNonWhiteSpace(
            principal?.FindFirst("sid")?.Value,
            principal?.FindFirst(ClaimTypes.Sid)?.Value,
            _currentUser.GetClaim("sid"),
            _currentUser.GetClaim(ClaimTypes.Sid),
            principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value,
            principal?.FindFirst("jti")?.Value,
            _currentUser.GetClaim("jti"),
            _currentUser.GetClaim(JwtRegisteredClaimNames.Jti)
        );

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        return ComputeSha256Hex(sessionId.Trim());
    }

    private static string? FirstNonWhiteSpace(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private async Task<SudoTicketCacheRecord?> GetActiveSessionRecordAsync(
        Guid adminId,
        string sessionHash,
        CancellationToken ct
    )
    {
        var jti = await _distributedCache.GetStringAsync(BuildSessionKey(adminId, sessionHash), ct);
        if (string.IsNullOrWhiteSpace(jti))
        {
            return null;
        }

        return await GetTicketRecordByJtiAsync(jti, ct);
    }

    private async Task<SudoTicketCacheRecord?> GetTicketRecordByJtiAsync(
        string jti,
        CancellationToken ct
    )
    {
        var json = await _distributedCache.GetStringAsync(BuildTicketKey(jti), ct);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SudoTicketCacheRecord>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string SignTicket(SudoTicketPayload payload)
    {
        var payloadJson = JsonSerializer.SerializeToUtf8Bytes(payload);
        var payloadB64 = WebAuthnChallengeHelper.ToBase64Url(payloadJson);
        var headerAndPayload = $"v1.{payloadB64}";
        using var hmac = new HMACSHA256(_signingKey);
        var sigBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(headerAndPayload));
        var sigB64 = WebAuthnChallengeHelper.ToBase64Url(sigBytes);
        return $"{headerAndPayload}.{sigB64}";
    }

    private bool TryVerifyTokenSignature(string rawToken, out SudoTicketPayload? payload)
    {
        payload = null;
        var parts = rawToken.Split('.');
        if (parts.Length != 3 || !string.Equals(parts[0], "v1", StringComparison.Ordinal))
        {
            return false;
        }

        var providedSig = WebAuthnChallengeHelper.FromBase64Url(parts[2]);
        if (providedSig.Length != 32)
        {
            return false;
        }

        var headerAndPayloadBytes = Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}");
        using var hmac = new HMACSHA256(_signingKey);
        var expectedSig = hmac.ComputeHash(headerAndPayloadBytes);
        if (!CryptographicOperations.FixedTimeEquals(expectedSig, providedSig))
        {
            return false;
        }

        var payloadBytes = WebAuthnChallengeHelper.FromBase64Url(parts[1]);
        if (payloadBytes.Length == 0)
        {
            return false;
        }

        try
        {
            var decoded = JsonSerializer.Deserialize<SudoTicketPayload>(payloadBytes);
            if (decoded is null || string.IsNullOrWhiteSpace(decoded.TicketJti))
            {
                return false;
            }

            payload = decoded;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
