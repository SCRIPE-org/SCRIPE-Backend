using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get role by ID — cached for 10 minutes
/// </summary>
public sealed record GetRoleByIdQuery(string Id) : IQuery<Result<RoleResponse>>, ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => $"Roles:{NormalizeToken(Id)}";

    internal static string NormalizeToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return string.Empty;
        }

        var normalized = token.Replace('-', '+').Replace('_', '/');
        switch (normalized.Length % 4)
        {
            case 2:
                normalized += "==";
                break;
            case 3:
                normalized += "=";
                break;
        }

        var buffer = new byte[(normalized.Length / 4 + 1) * 3];
        if (
            Convert.TryFromBase64String(normalized, buffer, out var bytesWritten)
            && bytesWritten > 0
        )
        {
            return Convert
                .ToBase64String(buffer.AsSpan(0, bytesWritten))
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        return token;
    }

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
