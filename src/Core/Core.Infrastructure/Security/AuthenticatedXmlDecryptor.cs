using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Security;

/// <summary>
/// Decrypts AES-256-GCM protected ASP.NET Core Data Protection key-ring XML elements, supporting rotated keys.
/// </summary>
public sealed class AuthenticatedXmlDecryptor : IXmlDecryptor
{
    private readonly DataProtectionKeyMaterial _keyMaterial;

    /// <summary>
    /// Initializes an XML decryptor from DI services for ASP.NET Core Data Protection SimpleActivator.
    /// </summary>
    public AuthenticatedXmlDecryptor(IServiceProvider services)
        : this(
            (
                services ?? throw new ArgumentNullException(nameof(services))
            ).GetRequiredService<DataProtectionKeyMaterial>()
        ) { }

    /// <summary>
    /// Initializes an XML decryptor backed by active and previous Data Protection key material.
    /// </summary>
    public AuthenticatedXmlDecryptor(DataProtectionKeyMaterial keyMaterial)
    {
        _keyMaterial = keyMaterial ?? throw new ArgumentNullException(nameof(keyMaterial));
    }

    /// <summary>
    /// Decrypts and verifies an authenticated AES-256-GCM XML envelope, failing closed on tamper or key mismatch.
    /// </summary>
    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);

        if (
            !string.Equals(encryptedElement.Name.LocalName, "value", StringComparison.Ordinal)
            || !string.Equals(
                encryptedElement.Attribute("version")?.Value,
                AuthenticatedXmlEncryptor.FormatVersion,
                StringComparison.Ordinal
            )
            || !string.Equals(
                encryptedElement.Attribute("alg")?.Value,
                AuthenticatedXmlEncryptor.AlgorithmId,
                StringComparison.Ordinal
            )
        )
        {
            throw new CryptographicException(
                "Unsupported or malformed encrypted Data Protection XML envelope."
            );
        }

        var nonceText = encryptedElement.Element("nonce")?.Value;
        var tagText = encryptedElement.Element("tag")?.Value;
        var ciphertextText = encryptedElement.Element("ciphertext")?.Value;

        if (
            string.IsNullOrWhiteSpace(nonceText)
            || string.IsNullOrWhiteSpace(tagText)
            || ciphertextText is null
        )
        {
            throw new CryptographicException(
                "Encrypted Data Protection XML envelope is missing required fields."
            );
        }

        byte[] nonce;
        byte[] tag;
        byte[] ciphertext;
        try
        {
            nonce = Convert.FromBase64String(nonceText);
            tag = Convert.FromBase64String(tagText);
            ciphertext = Convert.FromBase64String(ciphertextText);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException(
                "Encrypted Data Protection XML envelope contains invalid Base64 data.",
                ex
            );
        }

        if (
            nonce.Length != AuthenticatedXmlEncryptor.NonceSizeBytes
            || tag.Length != AuthenticatedXmlEncryptor.TagSizeBytes
        )
        {
            throw new CryptographicException(
                "Encrypted Data Protection XML envelope has invalid nonce or tag length."
            );
        }

        var keys = _keyMaterial.CopyDecryptionKeys();
        var plaintext = new byte[ciphertext.Length];

        try
        {
            foreach (var key in keys)
            {
                try
                {
                    using var aes = new AesGcm(key, AuthenticatedXmlEncryptor.TagSizeBytes);
                    aes.Decrypt(
                        nonce,
                        ciphertext,
                        tag,
                        plaintext,
                        AuthenticatedXmlEncryptor.AssociatedData
                    );
                    return ParseXmlSafely(plaintext);
                }
                catch (CryptographicException)
                {
                    CryptographicOperations.ZeroMemory(plaintext);
                }
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            foreach (var key in keys)
                CryptographicOperations.ZeroMemory(key);
        }

        throw new CryptographicException(
            "Unable to decrypt Data Protection XML key element with any configured key."
        );
    }

    private static XElement ParseXmlSafely(byte[] utf8XmlBytes)
    {
        using var stream = new MemoryStream(utf8XmlBytes, writable: false);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var reader = XmlReader.Create(stream, settings);
        return XElement.Load(reader);
    }
}
