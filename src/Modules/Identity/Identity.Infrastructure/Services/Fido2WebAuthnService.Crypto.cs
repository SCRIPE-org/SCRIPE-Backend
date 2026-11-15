using System.Formats.Cbor;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// CBOR attestation parsing and COSE signature verification for <see cref="Fido2WebAuthnService"/>.
/// </summary>
public sealed partial class Fido2WebAuthnService
{
    private static (byte[] AuthData, string Fmt) ParseAttestationObject(byte[] attestationObject)
    {
        var reader = new CborReader(attestationObject);
        reader.ReadStartMap();

        byte[]? authData = null;
        var fmt = "none";

        while (reader.PeekState() != CborReaderState.EndMap)
        {
            var key = reader.ReadTextString();
            switch (key)
            {
                case "authData":
                    authData = reader.ReadByteString();
                    break;
                case "fmt":
                    fmt = reader.ReadTextString();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }
        reader.ReadEndMap();

        if (authData is null)
            throw new InvalidOperationException("Missing authData in attestation object");

        return (authData, fmt);
    }

    private static (
        byte[] RpIdHash,
        byte Flags,
        uint SignCount,
        byte[] CredentialId,
        byte[] PublicKey
    ) ParseAuthenticatorData(byte[] authData)
    {
        if (authData == null || authData.Length < 37)
            throw new InvalidOperationException("Authenticator data is too short: expected at least 37 bytes");

        var rpIdHash = authData[..32];
        var flags = authData[32];
        var signCount = BitConverter.ToUInt32(
            [authData[36], authData[35], authData[34], authData[33]]
        );

        var offset = 37;

        if ((flags & 0x40) == 0)
            throw new InvalidOperationException("No attested credential data");

        if (authData.Length < offset + 18)
            throw new InvalidOperationException("Authenticator data is too short for attested credential data header");

        offset += 16;

        var credIdLen = (authData[offset] << 8) | authData[offset + 1];
        offset += 2;

        if (authData.Length < offset + credIdLen)
            throw new InvalidOperationException($"Authenticator data is too short for credential ID of length {credIdLen}");

        var credentialId = authData[offset..(offset + credIdLen)];
        offset += credIdLen;

        var publicKey = authData[offset..];
        if (publicKey.Length == 0)
            throw new InvalidOperationException("Missing public key data in authenticator data");

        return (rpIdHash, flags, signCount, credentialId, publicKey);
    }

    private bool VerifySignature(byte[] publicKeyCbor, byte[] signedData, byte[] signature)
    {
        try
        {
            var reader = new CborReader(publicKeyCbor);
            reader.ReadStartMap();

            int? kty = null;
            int? alg = null;
            byte[]? xCoord = null;
            byte[]? yCoord = null;
            byte[]? nValue = null;
            byte[]? eValue = null;

            while (reader.PeekState() != CborReaderState.EndMap)
            {
                var key = reader.ReadInt32();
                switch (key)
                {
                    case 1:
                        kty = reader.ReadInt32();
                        break;
                    case 3:
                        alg = reader.ReadInt32();
                        break;
                    case -1:
                        if (reader.PeekState() == CborReaderState.ByteString)
                            nValue = reader.ReadByteString();
                        else
                            _ = reader.ReadInt32();
                        break;
                    case -2:
                        if (reader.PeekState() == CborReaderState.ByteString)
                        {
                            var bytes = reader.ReadByteString();
                            if (kty == 2)
                                xCoord = bytes;
                            else
                                eValue = bytes;
                        }
                        else
                            reader.SkipValue();
                        break;
                    case -3:
                        yCoord = reader.ReadByteString();
                        break;
                    default:
                        reader.SkipValue();
                        break;
                }
            }
            reader.ReadEndMap();

            // ES256 (ECDSA P-256 with SHA-256)
            if (alg == -7 && kty == 2 && xCoord != null && yCoord != null)
            {
                using var ecdsa = ECDsa.Create(
                    new ECParameters
                    {
                        Curve = ECCurve.NamedCurves.nistP256,
                        Q = new ECPoint { X = xCoord, Y = yCoord },
                    }
                );

                return ecdsa.VerifyData(signedData, signature, HashAlgorithmName.SHA256);
            }

            // RS256 (RSA PKCS#1 v1.5 with SHA-256)
            if (alg == -257 && kty == 3 && nValue != null && eValue != null)
            {
                using var rsa = RSA.Create(
                    new RSAParameters { Modulus = nValue, Exponent = eValue }
                );

                return rsa.VerifyData(
                    signedData,
                    signature,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1
                );
            }

            _logger.LogWarning("Unsupported COSE algorithm: kty={Kty}, alg={Alg}", kty, alg);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Signature verification failed");
            return false;
        }
    }
}
