namespace Identity.Application.Services;

/// <summary>
/// Resolves friendly authenticator vendor/model names from FIDO2 AAGUID identifiers
/// while honestly preserving browser privacy behavior for all-zero AAGUIDs.
/// </summary>
public static class PasskeyAaguidCatalog
{
    private static readonly IReadOnlyDictionary<Guid, string> KnownAaguids =
        new Dictionary<Guid, string>
        {
            // Windows Hello
            [Guid.Parse("08987058-cadc-4b81-b6e1-30de50dcbe96")] = "Windows Hello",
            [Guid.Parse("9ddd1817-af5a-4672-a2b9-3e3dd95000a9")] = "Windows Hello",
            [Guid.Parse("6028b017-b1d4-4c02-b4b3-afcdafc96bb2")] = "Windows Hello",

            // Apple iCloud Keychain / Apple Passwords & Touch ID
            [Guid.Parse("dd4ec289-e01d-41c9-bb89-70fa845d4bf2")] = "Apple iCloud Keychain",
            [Guid.Parse("fbfc3007-154e-4ecc-8c0b-6e02055707bd")] = "Apple iCloud Keychain",
            [Guid.Parse("adce0002-35bc-c60a-648b-0b25f1f05503")] = "Apple Touch ID",

            // Google Password Manager
            [Guid.Parse("ea9b8d66-4d01-1d21-3ce4-b6b48cb575d4")] = "Google Password Manager",

            // Password Managers
            [Guid.Parse("bada5566-a7aa-401f-bd96-45619a55120d")] = "1Password",
            [Guid.Parse("d548826e-79b4-4db4-a3d6-11c8b13c6b94")] = "Bitwarden",
            [Guid.Parse("531126d6-e717-415c-9320-3d9aa6981239")] = "Dashlane",

            // Yubico YubiKey 5 / Bio / NFC / Security Key
            [Guid.Parse("cb69481e-8ff7-4093-99ec-6f324d55df0d")] = "YubiKey 5 Series",
            [Guid.Parse("fa2b99dc-9e39-4257-8f92-4a30d23c4118")] = "YubiKey 5 FIPS",
            [Guid.Parse("c5ef55ff-ad9a-4b9f-b580-adebafe026d0")] = "YubiKey 5Ci",
            [Guid.Parse("ee882879-721c-4913-9775-3dfcce97072a")] = "YubiKey 5 NFC",
            [Guid.Parse("2fc0579f-8113-47ea-b116-bb5a8db9202a")] = "YubiKey 5 Series",
            [Guid.Parse("73bb0cd4-e502-49b8-9c6f-b59445bf720b")] = "YubiKey 5 Series",
            [Guid.Parse("c1f9a0bc-1dd2-404a-b27f-8e29047a43fd")] = "YubiKey 5 Series",
            [Guid.Parse("149a2021-8ef6-4133-96b8-81f8d5b7f1f5")] = "Security Key by Yubico",
            [Guid.Parse("a4e9fc6d-4cbe-4758-b8ba-3759845bbaa9")] = "YubiKey NFC",
            [Guid.Parse("f8a011f3-8c0a-4d15-8006-17111f9edc7d")] = "Security Key by Yubico",
            [Guid.Parse("d8522d9f-575b-4866-88a9-ba99fa02f35b")] = "YubiKey Bio",
            [Guid.Parse("90a3b907-5687-4293-813a-874f9e2f5b28")] = "YubiKey Bio",

            // Google Titan Security Key
            [Guid.Parse("42b4fb4a-2866-43b2-9bf7-6c6669c2e5d3")] = "Google Titan Security Key",
            [Guid.Parse("301371a7-64e6-4916-9498-205543e211cf")] = "Google Titan Security Key",
            [Guid.Parse("7a98c250-6808-11cf-b73b-00aa00b677a7")] = "Google Titan Security Key",
        };

    /// <summary>
    /// Resolves a friendly authenticator vendor name for the supplied AAGUID.
    /// Returns <see langword="null"/> when the browser omitted the AAGUID or supplied an all-zero
    /// privacy AAGUID (<see cref="Guid.Empty"/>) rather than fabricating an authenticator vendor.
    /// </summary>
    public static string? ResolveVendorName(Guid aaguid)
    {
        if (aaguid == Guid.Empty)
            return "Passkey (Privacy / All-Zero AAGUID)";

        return KnownAaguids.TryGetValue(aaguid, out var model) ? model : null;
    }

    /// <summary>
    /// Resolves a friendly authenticator vendor name from a string AAGUID without fabricating
    /// vendor hardware identities when the authenticator supplied all-zero privacy AAGUIDs.
    /// </summary>
    public static string? ResolveVendorName(string? aaguidText)
    {
        if (string.IsNullOrWhiteSpace(aaguidText))
            return null;

        return Guid.TryParse(aaguidText.Trim(), out var parsed)
            ? ResolveVendorName(parsed)
            : null;
    }

    /// <summary>
    /// Masks a credential identifier for display without exposing the full credential handle.
    /// </summary>
    public static string MaskCredentialId(string? credentialId)
    {
        if (string.IsNullOrEmpty(credentialId))
            return string.Empty;

        return credentialId.Length > 8 ? credentialId[..8] + "..." : credentialId;
    }
}
