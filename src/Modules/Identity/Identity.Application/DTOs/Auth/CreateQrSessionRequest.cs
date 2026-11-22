namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /qr-login/session</summary>
public sealed record CreateQrSessionRequest(string? TenantId);
