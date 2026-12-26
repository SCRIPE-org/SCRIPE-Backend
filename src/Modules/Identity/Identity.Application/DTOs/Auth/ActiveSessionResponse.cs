namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for an active operational user session
/// </summary>
public sealed record ActiveSessionResponse(
    string Id,
    string? DeviceInfo,
    string? IpAddress,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    bool IsCurrent,
    bool IsImpersonated = false,
    string? ImpersonatorUserId = null
);
