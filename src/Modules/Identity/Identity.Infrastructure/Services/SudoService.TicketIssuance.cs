using System.Text.Json;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Session-bound Sudo ticket caching and passkey credential lookup helpers for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    private async Task<SudoVerifyResponseDto> IssueBoundTicketInternalAsync(
        Guid adminId,
        string sessionHash,
        string methodUsed,
        string mandatoryFactorPolicy,
        CancellationToken ct
    )
    {
        var normalizedMethod = methodUsed.Trim().ToLowerInvariant();
        var issuedAtUtc = DateTime.UtcNow;
        var expiresAtUtc = issuedAtUtc.Add(ElevationTtl);
        var ticketJti = Guid.NewGuid().ToString("N");

        var payload = new SudoTicketPayload(
            TicketJti: ticketJti,
            AdminId: adminId,
            SessionHash: sessionHash,
            MethodUsed: normalizedMethod,
            IssuedAtUnix: new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds(),
            ExpiresAtUnix: new DateTimeOffset(expiresAtUtc).ToUnixTimeSeconds()
        );

        var signedToken = SignTicket(payload);
        var tokenSha256 = ComputeSha256Hex(signedToken);

        var cacheRecord = new SudoTicketCacheRecord(
            TicketJti: ticketJti,
            AdminId: adminId,
            SessionHash: sessionHash,
            MethodUsed: normalizedMethod,
            TokenSha256: tokenSha256,
            IssuedAtUtc: issuedAtUtc,
            ExpiresAtUtc: expiresAtUtc
        );

        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = new DateTimeOffset(expiresAtUtc),
        };

        var sessionKey = BuildSessionKey(adminId, sessionHash);
        var previousJti = await _distributedCache.GetStringAsync(sessionKey, ct);
        if (!string.IsNullOrWhiteSpace(previousJti))
        {
            await _distributedCache.RemoveAsync(BuildTicketKey(previousJti), ct);
        }

        await _distributedCache.SetStringAsync(
            BuildTicketKey(ticketJti),
            JsonSerializer.Serialize(cacheRecord),
            entryOptions,
            ct
        );
        await _distributedCache.SetStringAsync(sessionKey, ticketJti, entryOptions, ct);

        await _auditService.LogSecurityEventAsync(
            "SudoElevated",
            $"AdminId={adminId}; Method={normalizedMethod}; Policy={mandatoryFactorPolicy}; ExpiresAtUtc={expiresAtUtc:O}",
            ct
        );

        return new SudoVerifyResponseDto(
            IsActive: true,
            SudoToken: signedToken,
            ExpiresAtUtc: expiresAtUtc,
            MethodUsed: normalizedMethod,
            ExpiresInSeconds: ElevationTtlSeconds,
            MandatoryFactorPolicy: mandatoryFactorPolicy
        );
    }

    private async Task<AdminPasskey?> FindOwnedPasskeyAsync(
        string credentialIdInput,
        CancellationToken ct
    )
    {
        var rawBytes = WebAuthnChallengeHelper.FromBase64Url(credentialIdInput);
        if (rawBytes.Length > 0)
        {
            var b64Url = WebAuthnChallengeHelper.ToBase64Url(rawBytes);
            var std = Convert.ToBase64String(rawBytes);
            var byB64Url = await _passkeyRepository.GetByCredentialIdAsync(b64Url, ct);
            if (byB64Url is not null)
            {
                return byB64Url;
            }

            if (!string.Equals(b64Url, std, StringComparison.Ordinal))
            {
                var byStd = await _passkeyRepository.GetByCredentialIdAsync(std, ct);
                if (byStd is not null)
                {
                    return byStd;
                }
            }
        }

        return await _passkeyRepository.GetByCredentialIdAsync(credentialIdInput.Trim(), ct);
    }
}
