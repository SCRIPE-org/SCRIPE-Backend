using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Registration ceremony operations for <see cref="Fido2PasskeyService"/> powered by <c>Fido2NetLib</c>.
/// </summary>
public sealed partial class Fido2PasskeyService
{
    /// <inheritdoc />
    public async Task<(RegistrationOptionsDto Options, byte[] Challenge)> BeginRegistrationAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds
    )
    {
        var result = await BeginRegistrationWithModeAsync(
            adminId,
            userName,
            displayName,
            existingCredentialIds
        );
        return (result.Options, result.Challenge);
    }

    /// <inheritdoc />
    public Task<PasskeyRegistrationBeginResult> BeginRegistrationWithModeAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds,
        string? mode = null,
        string? origin = null,
        CancellationToken ct = default
    )
    {
        var (attachment, residentKey, _, canonicalMode) = ResolveAttachmentMode(mode);
        var fido2 = CreateFido2Client(
            origin,
            out var resolvedOrigin,
            out var resolvedRpId,
            allowRefererFallback: true
        );

        var excludeDescriptors = existingCredentialIds
            .Where(id => id.Length > 0)
            .Select(id => new PublicKeyCredentialDescriptor(id))
            .ToList();

        var effectiveDisplayName = string.IsNullOrWhiteSpace(displayName)
            ? userName
            : displayName.Trim();

        var cco = fido2.RequestNewCredential(
            new RequestNewCredentialParams
            {
                User = new Fido2User
                {
                    Id = adminId.ToByteArray(),
                    Name = userName,
                    DisplayName = effectiveDisplayName,
                },
                ExcludeCredentials = excludeDescriptors,
                AuthenticatorSelection = new Fido2NetLib.AuthenticatorSelection
                {
                    AuthenticatorAttachment = attachment,
                    ResidentKey = residentKey,
                    UserVerification = ParseUserVerification(_options.UserVerification),
                },
                AttestationPreference = ParseAttestationPreference(_options.Attestation),
            }
        );

        var dto = new RegistrationOptionsDto(
            RpId: cco.Rp.Id ?? resolvedRpId,
            RpName: cco.Rp.Name,
            PubKeyCredParams: cco.PubKeyCredParams.Select(p => new PublicKeyCredentialParam(
                    "public-key",
                    (int)p.Alg
                ))
                .ToList(),
            Timeout: (int)cco.Timeout,
            Attestation: cco.Attestation.ToString().ToLowerInvariant(),
            AuthenticatorSelection: new Identity.Application.DTOs.Auth.AuthenticatorSelection(
                ResidentKey: residentKey.ToString().ToLowerInvariant(),
                UserVerification: (
                    cco.AuthenticatorSelection?.UserVerification
                    ?? UserVerificationRequirement.Preferred
                )
                    .ToString()
                    .ToLowerInvariant(),
                AuthenticatorAttachment: attachment switch
                {
                    AuthenticatorAttachment.Platform => "platform",
                    AuthenticatorAttachment.CrossPlatform => "cross-platform",
                    _ => null,
                }
            )
        );

        return Task.FromResult(
            new PasskeyRegistrationBeginResult(
                Options: dto,
                Challenge: cco.Challenge,
                OptionsJson: cco.ToJson(),
                AttachmentMode: canonicalMode,
                ResolvedOrigin: resolvedOrigin
            )
        );
    }

    /// <inheritdoc />
    public async Task<(
        byte[] CredentialId,
        byte[] PublicKey,
        uint SignCount,
        bool IsDiscoverable
    )> CompleteRegistrationAsync(
        byte[] challenge,
        string attestationObjectBase64,
        string clientDataJsonBase64
    )
    {
        var origin = WebAuthnChallengeHelper.GetOriginFromClientDataJson(
            clientDataJsonBase64,
            _logger
        );
        var fido2 = CreateFido2Client(
            origin,
            out var resolvedOrigin,
            out var resolvedRpId,
            allowRefererFallback: false
        );
        var fallbackOptions = fido2.RequestNewCredential(
            new RequestNewCredentialParams
            {
                User = new Fido2User
                {
                    Id = [1],
                    Name = "admin",
                    DisplayName = "Admin",
                },
                AttestationPreference = AttestationConveyancePreference.None,
            }
        );
        fallbackOptions.Challenge = challenge;

        var verified = await CompleteRegistrationWithOptionsAsync(
            fallbackOptions.ToJson(),
            credentialId: null,
            attestationObjectBase64,
            clientDataJsonBase64,
            expectedOrigin: resolvedOrigin
        );

        return (
            verified.CredentialId,
            verified.PublicKey,
            verified.SignCount,
            verified.IsDiscoverable
        );
    }

    /// <inheritdoc />
    public async Task<PasskeyAttestationVerificationResult> CompleteRegistrationWithOptionsAsync(
        string optionsJson,
        byte[]? credentialId,
        string attestationObjectBase64,
        string clientDataJsonBase64,
        IReadOnlyList<string>? clientTransports = null,
        Func<byte[], CancellationToken, Task<bool>>? isCredentialUnique = null,
        string? expectedOrigin = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
            throw new InvalidOperationException("Stored registration options JSON is missing.");

        var originalOptions = CredentialCreateOptions.FromJson(optionsJson);
        var attestationBytes = WebAuthnChallengeHelper.FromBase64Url(attestationObjectBase64);
        var clientDataBytes = WebAuthnChallengeHelper.FromBase64Url(clientDataJsonBase64);

        if (attestationBytes.Length == 0 || clientDataBytes.Length == 0)
            throw new InvalidOperationException("AttestationObject or ClientDataJSON is invalid.");

        var effectiveCredentialId = credentialId is { Length: > 0 }
            ? credentialId
            : ExtractCredentialIdFromAttestationObject(attestationBytes);

        var originToValidate = !string.IsNullOrWhiteSpace(expectedOrigin)
            ? expectedOrigin
            : WebAuthnChallengeHelper.GetOriginFromClientDataJson(clientDataJsonBase64, _logger);

        var fido2 = CreateFido2Client(
            originToValidate,
            out _,
            out _,
            allowRefererFallback: false
        );

        var rawResponse = new AuthenticatorAttestationRawResponse
        {
            Id = WebAuthnChallengeHelper.ToBase64Url(effectiveCredentialId),
            RawId = effectiveCredentialId,
            Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse
            {
                AttestationObject = attestationBytes,
                ClientDataJson = clientDataBytes,
                Transports =
                    ParseTransports(clientTransports) ?? Array.Empty<AuthenticatorTransport>(),
            },
        };

        var result = await fido2.MakeNewCredentialAsync(
            new MakeNewCredentialParams
            {
                AttestationResponse = rawResponse,
                OriginalOptions = originalOptions,
                IsCredentialIdUniqueToUserCallback = async (args, token) =>
                {
                    if (isCredentialUnique is null)
                        return true;

                    return await isCredentialUnique(args.CredentialId, token);
                },
            },
            ct
        );

        var isDiscoverable =
            originalOptions.AuthenticatorSelection?.ResidentKey == ResidentKeyRequirement.Required;

        var attestationType = !string.IsNullOrWhiteSpace(result.AttestationType)
            ? result.AttestationType
            : result.AttestationFormat ?? "none";

        var deviceType = result.IsBackupEligible ? "MultiDevice" : "SingleDevice";
        var transports = FormatTransports(result.Transports, clientTransports);

        _logger.LogInformation(
            "Fido2NetLib verified passkey attestation: Format={Format}, AaGuid={AaGuid}, DeviceType={DeviceType}, BackedUp={BackedUp}",
            result.AttestationFormat,
            result.AaGuid,
            deviceType,
            result.IsBackedUp
        );

        return new PasskeyAttestationVerificationResult(
            CredentialId: result.Id,
            PublicKey: result.PublicKey,
            SignCount: result.SignCount,
            IsDiscoverable: isDiscoverable,
            AaGuid: result.AaGuid,
            AttestationType: attestationType,
            DeviceType: deviceType,
            IsBackedUp: result.IsBackedUp,
            Transports: transports
        );
    }
}
