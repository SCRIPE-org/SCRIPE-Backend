using Core.Application.Abstractions;

namespace API.Controllers.Contacts;

/// <summary>
/// Shared strict encrypted-ID parser for all Contacts API controllers.
/// Enforces a 128-character transport cap, rejects plaintext GUID strings, and rejects empty GUIDs.
/// </summary>
internal static class ContactsRouteIdParser
{
    public const int MaxEncryptedReferenceLength = 128;

    public static bool TryDecryptId(IIdEncryptionService idEncryption, string? token, out Guid id)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token)
            || token.Length > MaxEncryptedReferenceLength
            || Guid.TryParse(token, out _)
                ? null
                : idEncryption.TryDecrypt(token);
        id = decrypted.GetValueOrDefault();
        return decrypted.HasValue && id != Guid.Empty;
    }

    public static bool TryDecryptOptionalId(
        IIdEncryptionService idEncryption,
        string? token,
        out Guid? id
    )
    {
        if (token is null)
        {
            id = null;
            return true;
        }

        if (TryDecryptId(idEncryption, token, out var decrypted))
        {
            id = decrypted;
            return true;
        }

        id = null;
        return false;
    }
}
