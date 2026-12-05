using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Core.Infrastructure.Security;

/// <summary>
/// Encrypts ASP.NET Core Data Protection key-ring XML elements using AES-256-GCM with domain-separated AAD.
/// </summary>
public sealed class AuthenticatedXmlEncryptor : IXmlEncryptor
{
    internal const string FormatVersion = "1";
    internal const string AlgorithmId = "A256GCM";
    internal const int NonceSizeBytes = 12;
    internal const int TagSizeBytes = 16;

    internal static readonly byte[] AssociatedData = Encoding.UTF8.GetBytes(
        "scripe:dataprotection:xmlkey:v1"
    );

    private readonly DataProtectionKeyMaterial _keyMaterial;

    /// <summary>
    /// Initializes an XML encryptor backed by the derived Data Protection key material.
    /// </summary>
    public AuthenticatedXmlEncryptor(DataProtectionKeyMaterial keyMaterial)
    {
        _keyMaterial = keyMaterial ?? throw new ArgumentNullException(nameof(keyMaterial));
    }

    /// <summary>
    /// Encrypts a plaintext Data Protection XML key element into an authenticated AES-256-GCM envelope.
    /// </summary>
    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        ArgumentNullException.ThrowIfNull(plaintextElement);

        var plaintext = Encoding.UTF8.GetBytes(
            plaintextElement.ToString(SaveOptions.DisableFormatting)
        );
        var nonce = RandomNumberGenerator.GetBytes(NonceSizeBytes);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSizeBytes];
        var key = _keyMaterial.CopyPrimaryKey();

        try
        {
            using var aes = new AesGcm(key, TagSizeBytes);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, AssociatedData);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
        }

        var encryptedElement = new XElement(
            "value",
            new XAttribute("version", FormatVersion),
            new XAttribute("alg", AlgorithmId),
            new XElement("nonce", Convert.ToBase64String(nonce)),
            new XElement("tag", Convert.ToBase64String(tag)),
            new XElement("ciphertext", Convert.ToBase64String(ciphertext))
        );

        return new EncryptedXmlInfo(encryptedElement, typeof(AuthenticatedXmlDecryptor));
    }
}
