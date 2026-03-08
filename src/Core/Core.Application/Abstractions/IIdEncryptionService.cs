namespace Core.Application.Abstractions;

/// <summary>
/// Service for encrypting/decrypting entity IDs for public exposure.
/// Prevents exposing internal database IDs to clients.
/// </summary>
public interface IIdEncryptionService
{
    /// <summary>
    /// Encrypt a Guid ID to a public string
    /// </summary>
    string Encrypt(Guid id);

    /// <summary>
    /// Decrypt a public string back to Guid
    /// </summary>
    Guid Decrypt(string encryptedId);

    /// <summary>
    /// Try to decrypt, returns null if invalid
    /// </summary>
    Guid? TryDecrypt(string encryptedId);

    /// <summary>
    /// Encrypt an integer ID to a public string
    /// </summary>
    string EncryptInt(int id);

    /// <summary>
    /// Decrypt a public string back to integer
    /// </summary>
    int DecryptInt(string encryptedId);

    /// <summary>
    /// Encrypt a plain text string to a public string
    /// </summary>
    string EncryptString(string plainText);

    /// <summary>
    /// Decrypt a public string back to plain text
    /// </summary>
    string DecryptString(string encryptedText);
}
