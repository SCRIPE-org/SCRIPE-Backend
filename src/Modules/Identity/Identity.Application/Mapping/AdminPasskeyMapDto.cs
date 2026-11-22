using AstraFlow.Mapper;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Identity.Domain.Entities.AdminPasskey"/>.
/// </summary>
public sealed class AdminPasskeyMapDto
{
    /// <summary>Gets or sets the encrypted passkey identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the friendly device name.</summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>Gets or sets the masked credential identifier preview.</summary>
    public string MaskedIdentifier { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(AdminPasskeyMaps), nameof(AdminPasskeyMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the UTC timestamp when this passkey was last used.</summary>
    [AstraValueConverter(
        typeof(AdminPasskeyMaps),
        nameof(AdminPasskeyMaps.IdentityNullableDateTime)
    )]
    public DateTime? LastUsedAt { get; set; }

    /// <summary>Gets or sets the comma-separated authenticator transports.</summary>
    public string? Transports { get; set; }

    /// <summary>Gets or sets whether the credential is discoverable (resident key).</summary>
    public bool IsDiscoverable { get; set; }

    /// <summary>Gets or sets the AAGUID string if present.</summary>
    public string? Aaguid { get; set; }

    /// <summary>Gets or sets the resolved vendor model name (or honest privacy label).</summary>
    public string? ModelName { get; set; }

    /// <summary>Gets or sets the registration attachment mode ("platform", "hybrid", or "cross-platform").</summary>
    public string? AttachmentMode { get; set; }

    /// <summary>Gets or sets the WebAuthn device type ("SingleDevice" or "MultiDevice").</summary>
    public string? DeviceType { get; set; }

    /// <summary>Gets or sets whether the credential is currently backed up.</summary>
    public bool IsBackedUp { get; set; }
}
