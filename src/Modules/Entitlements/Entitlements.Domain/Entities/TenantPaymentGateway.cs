using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Stores tenant-specific payment gateway credentials (e.g. PayPal, Paymob).
/// Allows tenants to use their own gateway accounts instead of the platform defaults.
/// Secrets are AES-encrypted at rest and never exposed to the frontend.
/// </summary>
public class TenantPaymentGateway : AuditableEntity<Guid>
{
    /// <summary>The tenant that owns these credentials.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The gateway provider (e.g., PayPal, Paymob).</summary>
    public PaymentGatewayType Gateway { get; set; }

    /// <summary>Whether this gateway configuration is enabled for the tenant.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Whether this should be the default gateway used when no specific gateway is requested.</summary>
    public bool IsDefault { get; set; }

    // ── Encrypted Secrets ──
    // MaxLength 2000 to accommodate AES block padding and base64 encoding
    // These should NEVER be returned in DTOs

    /// <summary>Encrypted API Key or Client ID.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? EncryptedApiKey { get; set; }

    /// <summary>Encrypted Secret Key or HMAC.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? EncryptedSecretKey { get; set; }

    /// <summary>Encrypted Webhook signing secret.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? EncryptedWebhookSecret { get; set; }

    // ── Safe Metadata ──

    /// <summary>Merchant ID (safe to display).</summary>
    [MaxLength(255)]
    public string? MerchantId { get; set; }

    /// <summary>User-friendly label for this connection (e.g. "My PayPal Business").</summary>
    [MaxLength(255)]
    public string? DisplayLabel { get; set; }

    /// <summary>Whether this is configured for sandbox/test mode or live production.</summary>
    public bool IsTestMode { get; set; } = true;

    // ── Health Tracking ──

    /// <summary>Whether a connectivity test successfully verified these credentials.</summary>
    public bool IsVerified { get; set; }

    /// <summary>When the last connectivity test was performed.</summary>
    public DateTime? LastVerifiedAt { get; set; }
}
