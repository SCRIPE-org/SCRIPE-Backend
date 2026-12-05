using Identity.Application.Services;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Passkey ownership lookup and localization helpers for <see cref="BiometricSudoVerifyHandler"/>.
/// </summary>
public sealed partial class BiometricSudoVerifyHandler
{
    private async Task<Domain.Entities.AdminPasskey?> FindOwnedPasskeyAsync(
        string credentialIdInput,
        CancellationToken ct
    )
    {
        var rawBytes = WebAuthnChallengeHelper.FromBase64Url(credentialIdInput);
        if (rawBytes.Length > 0)
        {
            var b64Url = WebAuthnChallengeHelper.ToBase64Url(rawBytes);
            var std = Convert.ToBase64String(rawBytes);
            var byB64Url = await _passkeyRepository.GetByCredentialIdAsync(b64Url, ct);
            if (byB64Url is not null)
                return byB64Url;

            if (!string.Equals(b64Url, std, StringComparison.Ordinal))
            {
                var byStd = await _passkeyRepository.GetByCredentialIdAsync(std, ct);
                if (byStd is not null)
                    return byStd;
            }
        }

        return await _passkeyRepository.GetByCredentialIdAsync(credentialIdInput.Trim(), ct);
    }

    private string L(string key, string fallback) =>
        IdentityLocalizationFallback.Get(_l, key, fallback);
}
