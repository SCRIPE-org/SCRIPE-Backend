using Core.Application.Abstractions;

namespace Identity.Application.Services;

/// <summary>
/// Fail-closed identifier resolver for encrypted or raw GUID command inputs.
/// Rejects blank, malformed, or <see cref="Guid.Empty"/> entries rather than silently dropping them.
/// </summary>
internal static class EncryptedIdListResolver
{
    /// <summary>
    /// Resolves every identifier in <paramref name="rawIds"/> via <see cref="IIdEncryptionService.TryDecrypt"/>
    /// with a non-empty <see cref="Guid.TryParse(string?, out Guid)"/> fallback, deduplicating in order.
    /// Returns <see langword="false"/> if any entry is blank, undecryptable, or <see cref="Guid.Empty"/>.
    /// </summary>
    internal static bool TryResolveAll(
        IEnumerable<string> rawIds,
        IIdEncryptionService? idEncryption,
        out List<Guid> resolved
    )
    {
        resolved = [];
        var seen = new HashSet<Guid>();
        foreach (var rawId in rawIds)
        {
            if (!TryResolveSingle(rawId, idEncryption, out var id))
            {
                resolved = [];
                return false;
            }

            if (seen.Add(id))
            {
                resolved.Add(id);
            }
        }

        return true;
    }

    /// <summary>
    /// Resolves an optional identifier. Returns <see langword="true"/> with <see langword="null"/>
    /// when <paramref name="rawId"/> is null or empty; fails closed on non-empty malformed inputs.
    /// </summary>
    internal static bool TryResolveOptional(
        string? rawId,
        IIdEncryptionService? idEncryption,
        out Guid? resolved
    )
    {
        if (string.IsNullOrEmpty(rawId))
        {
            resolved = null;
            return true;
        }

        if (TryResolveSingle(rawId, idEncryption, out var id))
        {
            resolved = id;
            return true;
        }

        resolved = null;
        return false;
    }

    private static bool TryResolveSingle(
        string? rawId,
        IIdEncryptionService? idEncryption,
        out Guid resolved
    )
    {
        if (string.IsNullOrWhiteSpace(rawId) || idEncryption is null)
        {
            resolved = Guid.Empty;
            return false;
        }

        var decrypted = idEncryption.TryDecrypt(rawId);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            resolved = decrypted.Value;
            return true;
        }

        resolved = Guid.Empty;
        return false;
    }
}
