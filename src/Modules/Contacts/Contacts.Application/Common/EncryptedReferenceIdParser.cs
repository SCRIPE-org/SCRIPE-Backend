using Core.Application.Abstractions;

namespace Contacts.Application.Common;

/// <summary>
/// Strict encrypted-ID parser for body-DTO references resolved inside <c>Contacts.Application</c>.
/// Enforces a 128-character transport cap, rejects plaintext GUID strings, and rejects empty GUIDs.
/// </summary>
internal static class EncryptedReferenceIdParser
{
    public const int MaxEncryptedReferenceLength = 128;

    public static bool TryDecryptId(IIdEncryptionService idEncryption, string? value, out Guid id)
    {
        if (
            string.IsNullOrWhiteSpace(value)
            || value.Length > MaxEncryptedReferenceLength
            || Guid.TryParse(value, out _)
        )
        {
            id = Guid.Empty;
            return false;
        }

        var decrypted = idEncryption.TryDecrypt(value);
        id = decrypted.GetValueOrDefault();
        return decrypted.HasValue && id != Guid.Empty;
    }

    public static bool TryDecryptOptionalId(
        IIdEncryptionService idEncryption,
        string? value,
        out Guid? id
    )
    {
        if (value is null)
        {
            id = null;
            return true;
        }

        if (TryDecryptId(idEncryption, value, out var decrypted))
        {
            id = decrypted;
            return true;
        }

        id = null;
        return false;
    }
}
