namespace Identity.Application.Abstractions;

/// <summary>
/// Result of 2FA setup containing secret and QR code.
/// </summary>
/// <param name="Secret">The TOTP shared secret key.</param>
/// <param name="QrCodeDataUri">The base64-encoded QR code data URI for authenticator enrollment.</param>
/// <param name="ManualEntryKey">The formatted manual entry key for authenticator apps.</param>
public record TfaSetupResult(string Secret, string QrCodeDataUri, string ManualEntryKey);
