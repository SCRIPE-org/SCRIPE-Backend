using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

public sealed partial class DownloadService : IPublicDownloadSessionService
{
    /// <inheritdoc />
    public async Task<string> GetOrCreatePublicSessionAsync(
        string filePath,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
    {
        var exp = expiration ?? TimeSpan.FromHours(1);
        var normalizedKey = BuildPublicSessionLookupKey(filePath);

        var existingSessionId = await _cacheService.GetAsync<string>(normalizedKey, ct);
        if (!string.IsNullOrWhiteSpace(existingSessionId))
        {
            var resolvedPath = await ValidateSessionAsync(existingSessionId, ct);
            if (string.Equals(resolvedPath, filePath, StringComparison.Ordinal))
            {
                return existingSessionId;
            }
        }

        var sessionId = await CreateDownloadSessionAsync(filePath, exp, ct);
        var pointerTtl =
            exp > TimeSpan.FromMinutes(10)
                ? exp - TimeSpan.FromMinutes(5)
                : TimeSpan.FromTicks(Math.Max(1, exp.Ticks / 2));

        await _cacheService.SetAsync(normalizedKey, sessionId, pointerTtl, ct);
        return sessionId;
    }

    private static string BuildPublicSessionLookupKey(string filePath)
    {
        var normalized = filePath.Trim().Replace('\\', '/');
        var hash = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))
            .ToLowerInvariant();
        return $"download:public-session:{hash}";
    }
}
