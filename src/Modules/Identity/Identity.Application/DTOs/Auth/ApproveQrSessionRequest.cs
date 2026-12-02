namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /qr-login/approve</summary>
public sealed record ApproveQrSessionRequest(string SessionToken, string? DeviceInfo);
