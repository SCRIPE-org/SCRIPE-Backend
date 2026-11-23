using Fido2NetLib;
using Fido2NetLib.Objects;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Authentication and Sudo assertion ceremony operations for <see cref="Fido2PasskeyService"/>
/// powered by <c>Fido2NetLib</c>.
/// </summary>
public sealed partial class Fido2PasskeyService
{
    /// <inheritdoc />
    public async Task<(
        AuthenticationOptionsDto Options,
        byte[] Challenge
    )> BeginAuthenticationAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials
    )
    {
        var result = await BeginAuthenticationWithOptionsAsync(allowedCredentials);
        return (result.Options, result.Challenge);
    }

    /// <inheritdoc />
    public Task<PasskeyAuthenticationBeginResult> BeginAuthenticationWithOptionsAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials,
        string? origin = null,
        CancellationToken ct = default
    )
    {
        var fido2 = CreateFido2Client(
            origin,
            out var resolvedOrigin,
            out var resolvedRpId,
            allowRefererFallback: true
        );

        var allowDescriptors =
            allowedCredentials
                ?.Where(ac => ac.CredentialId.Length > 0)
                .Select(ac => new PublicKeyCredentialDescriptor(
                    PublicKeyCredentialType.PublicKey,
                    ac.CredentialId,
                    ParseTransports(WebAuthnChallengeHelper.ParseTransportsCsv(ac.Transports))
                ))
                .ToList()
            ?? new List<PublicKeyCredentialDescriptor>();

        var ao = fido2.GetAssertionOptions(
            new GetAssertionOptionsParams
            {
                AllowedCredentials = allowDescriptors,
                UserVerification = UserVerificationRequirement.Required,
            }
        );

        var dto = new AuthenticationOptionsDto(
            RpId: ao.RpId ?? resolvedRpId,
            Timeout: (int)ao.Timeout,
            UserVerification: (ao.UserVerification ?? UserVerificationRequirement.Required)
                .ToString()
                .ToLowerInvariant()
        );

        return Task.FromResult(
            new PasskeyAuthenticationBeginResult(
                Options: dto,
                Challenge: ao.Challenge,
                OptionsJson: ao.ToJson(),
                ResolvedOrigin: resolvedOrigin
            )
        );
    }

    /// <inheritdoc />
    public async Task<(
        byte[] CredentialId,
        uint NewSignCount,
        byte[]? UserHandle
    )> VerifyAssertionAsync(
        byte[] challenge,
        byte[] credentialId,
        byte[] publicKey,
        uint storedSignCount,
        string authenticatorDataBase64,
        string clientDataJsonBase64,
        string signatureBase64
    )
    {
        var origin = WebAuthnChallengeHelper.GetOriginFromClientDataJson(
            clientDataJsonBase64,
            _logger
        );
        var fido2 = CreateFido2Client(
            origin,
            out var resolvedOrigin,
            out _,
            allowRefererFallback: false
        );
        var ao = fido2.GetAssertionOptions(
            new GetAssertionOptionsParams
            {
                AllowedCredentials = new[] { new PublicKeyCredentialDescriptor(credentialId) },
                UserVerification = UserVerificationRequirement.Required,
            }
        );
        ao.Challenge = challenge;

        var result = await VerifyAssertionWithOptionsAsync(
            ao.ToJson(),
            credentialId,
            publicKey,
            storedSignCount,
            authenticatorDataBase64,
            clientDataJsonBase64,
            signatureBase64,
            expectedOrigin: resolvedOrigin
        );

        return (result.CredentialId, result.NewSignCount, result.UserHandle);
    }

    /// <inheritdoc />
    public async Task<PasskeyAssertionVerificationResult> VerifyAssertionWithOptionsAsync(
        string optionsJson,
        byte[] credentialId,
        byte[] publicKey,
        uint storedSignCount,
        string authenticatorDataBase64,
        string clientDataJsonBase64,
        string signatureBase64,
        byte[]? userHandle = null,
        Func<byte[], byte[], CancellationToken, Task<bool>>? isUserHandleOwner = null,
        string? expectedOrigin = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
            throw new InvalidOperationException("Stored assertion options JSON is missing.");

        var originalOptions = AssertionOptions.FromJson(optionsJson);
        var authenticatorDataBytes = WebAuthnChallengeHelper.FromBase64Url(authenticatorDataBase64);
        var clientDataBytes = WebAuthnChallengeHelper.FromBase64Url(clientDataJsonBase64);
        var signatureBytes = WebAuthnChallengeHelper.FromBase64Url(signatureBase64);

        if (
            authenticatorDataBytes.Length < 37
            || clientDataBytes.Length == 0
            || signatureBytes.Length == 0
        )
        {
            throw new InvalidOperationException("Malformed WebAuthn assertion payload.");
        }

        // Explicitly require User Presence (UP) and User Verification (UV) per WebAuthn security policy.
        var parsedAuthData = AuthenticatorData.Parse(authenticatorDataBytes);
        if (!parsedAuthData.UserPresent)
            throw new InvalidOperationException(
                "Authenticator user presence (UP) flag is not set."
            );

        if (!parsedAuthData.UserVerified)
            throw new InvalidOperationException(
                "Authenticator user verification (UV) flag is required."
            );

        var effectiveExpectedOrigin = !string.IsNullOrWhiteSpace(expectedOrigin)
            ? expectedOrigin
            : WebAuthnChallengeHelper.GetOriginFromClientDataJson(clientDataJsonBase64, _logger);

        var fido2 = CreateFido2Client(
            effectiveExpectedOrigin,
            out _,
            out _,
            allowRefererFallback: false
        );

        var rawAssertion = new AuthenticatorAssertionRawResponse
        {
            Id = WebAuthnChallengeHelper.ToBase64Url(credentialId),
            RawId = credentialId,
            Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse
            {
                AuthenticatorData = authenticatorDataBytes,
                ClientDataJson = clientDataBytes,
                Signature = signatureBytes,
                UserHandle = userHandle,
            },
        };

        var result = await fido2.MakeAssertionAsync(
            new MakeAssertionParams
            {
                AssertionResponse = rawAssertion,
                OriginalOptions = originalOptions,
                StoredPublicKey = publicKey,
                StoredSignatureCounter = storedSignCount,
                IsUserHandleOwnerOfCredentialIdCallback = async (args, token) =>
                {
                    if (isUserHandleOwner is null)
                        return true;

                    return await isUserHandleOwner(args.CredentialId, args.UserHandle, token);
                },
            },
            ct
        );

        return new PasskeyAssertionVerificationResult(
            CredentialId: result.CredentialId,
            NewSignCount: result.SignCount,
            UserHandle: userHandle,
            IsBackedUp: result.IsBackedUp,
            UserVerified: parsedAuthData.UserPresent && parsedAuthData.UserVerified
        );
    }
}
