namespace Identity.Application.DTOs.Auth;

/// <summary>Response for QR session creation</summary>
/// <param name="SessionId">Encrypted session ID (for polling)</param>
/// <param name="SessionToken">Session token to encode in the QR code</param>
/// <param name="QrUrl">Deep link URL to embed in QR: scripe://qr-login?token={token}</param>
/// <param name="ExpiresAt">UTC expiration timestamp.</param>
public sealed record QrSessionCreatedResponse(
    string SessionId,
    string SessionToken,
    string QrUrl,
    DateTime ExpiresAt
);
