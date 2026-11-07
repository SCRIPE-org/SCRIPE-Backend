namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for an active admin session
/// </summary>
public sealed record ActiveSessionResponse(
    string Id,
    string? DeviceInfo,
    string? IpAddress,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    bool IsCurrent,
    bool IsImpersonated = false,
    string? ImpersonatorAdminId = null
);
