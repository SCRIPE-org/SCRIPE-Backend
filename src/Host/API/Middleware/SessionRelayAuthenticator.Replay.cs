using Core.Application.Abstractions;
using Microsoft.Extensions.Caching.Distributed;

namespace API.Middleware;

/// <summary>
/// Single-use nonce replay guard and strict HTTP header/body parsing helpers for
/// <see cref="SessionRelayAuthenticator"/> (<c>SEC-RELAY-01</c>).
/// </summary>
public sealed partial class SessionRelayAuthenticator
{
    private async Task<SessionRelayValidationOutcome?> TryConsumeNonceAsync(
        HttpContext context,
        string nonce,
        CancellationToken ct
    )
    {
        var cacheKey = $"session-relay:nonce:{nonce}";
        var cache = _cache ?? context.RequestServices?.GetService<ICacheService>();
        try
        {
            if (cache is not null)
            {
                var claimed = await cache.TryAddAsync(cacheKey, "1", NonceTtl, ct);
                return claimed
                    ? null
                    : SessionRelayValidationOutcome.Fail(
                        StatusCodes.Status401Unauthorized,
                        "SESSION_RELAY_REPLAYED",
                        "Session relay nonce has already been consumed."
                    );
            }

            var dist = _distributedCache
                ?? context.RequestServices?.GetService<IDistributedCache>();
            if (dist is null)
            {
                return SessionRelayValidationOutcome.Fail(
                    StatusCodes.Status503ServiceUnavailable,
                    "SESSION_RELAY_UNAVAILABLE",
                    "Session relay replay store is unavailable."
                );
            }

            await FallbackNonceLock.WaitAsync(ct);
            try
            {
                var existing = await dist.GetStringAsync(cacheKey, ct);
                if (existing is not null)
                {
                    return SessionRelayValidationOutcome.Fail(
                        StatusCodes.Status401Unauthorized,
                        "SESSION_RELAY_REPLAYED",
                        "Session relay nonce has already been consumed."
                    );
                }

                await dist.SetStringAsync(
                    cacheKey,
                    "1",
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = NonceTtl },
                    ct
                );
                return null;
            }
            finally
            {
                FallbackNonceLock.Release();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SessionRelay: Nonce replay store check failed; failing closed.");
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "SESSION_RELAY_UNAVAILABLE",
                "Session relay replay store is unavailable."
            );
        }
    }

    private static bool TryGetSingleHeader(HttpRequest request, string headerName, out string value)
    {
        value = string.Empty;
        if (!request.Headers.TryGetValue(headerName, out var values) || values.Count != 1)
            return false;

        var candidate = values[0];
        if (string.IsNullOrWhiteSpace(candidate) || candidate.IndexOfAny(['\r', '\n']) >= 0)
            return false;

        value = candidate.Trim();
        return true;
    }

    private static bool IsValidNonce(string nonce)
    {
        if (nonce.Length is < 16 or > 128)
            return false;

        foreach (var ch in nonce)
        {
            var allowed =
                ch
                is (>= '0' and <= '9')
                    or (>= 'a' and <= 'z')
                    or (>= 'A' and <= 'Z')
                    or '-'
                    or '_';
            if (!allowed)
                return false;
        }

        return true;
    }

    private static bool IsLowerHex64(string value)
    {
        if (value.Length != 64)
            return false;

        foreach (var ch in value)
        {
            if (ch is not ((>= '0' and <= '9') or (>= 'a' and <= 'f')))
                return false;
        }

        return true;
    }

    private static async Task<byte[]> ReadRequestBodyBytesAsync(
        HttpRequest request,
        CancellationToken ct
    )
    {
        request.EnableBuffering();
        request.Body.Position = 0;
        using var ms = new MemoryStream();
        await request.Body.CopyToAsync(ms, ct);
        request.Body.Position = 0;
        return ms.ToArray();
    }
}
