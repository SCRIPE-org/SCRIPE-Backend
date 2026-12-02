using Identity.Application.DTOs.Auth;

namespace Identity.Application.Abstractions;

/// <summary>
/// Registration options returned by <see cref="IWebAuthnService.BeginRegistrationAsync"/>.
/// Lightweight DTO that avoids leaking Fido2NetLib types into the Application layer.
/// </summary>
/// <param name="RpId">The relying party identifier.</param>
/// <param name="RpName">The relying party display name.</param>
/// <param name="PubKeyCredParams">Supported public key credential algorithms.</param>
/// <param name="Timeout">Ceremony timeout in milliseconds.</param>
/// <param name="Attestation">Attestation conveyance preference.</param>
/// <param name="AuthenticatorSelection">Authenticator selection criteria.</param>
public sealed record RegistrationOptionsDto(
    string RpId,
    string RpName,
    IReadOnlyList<PublicKeyCredentialParam> PubKeyCredParams,
    int Timeout,
    string Attestation,
    AuthenticatorSelection AuthenticatorSelection
);
