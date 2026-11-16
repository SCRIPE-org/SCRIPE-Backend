namespace Identity.Application.DTOs.Auth;

/// <summary>Passkey info for management UI</summary>
public sealed record PasskeyListResponse(
    string Id, // Encrypted
    string DeviceName,
    string CredentialIdMasked, // First 8 chars + "..."
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    string? Transports,
    bool IsDiscoverable,
    string? Aaguid = null,
    string? ModelName = null,
    string? AttachmentMode = null,
    string? DeviceType = null,
    bool IsBackedUp = false
);
