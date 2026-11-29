namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /qr-login/reject</summary>
public sealed record RejectQrSessionRequest(string SessionToken);
