using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Ephemeral session tracking a self-service signup in progress.
///
/// Created at the end of the register call for TRIAL/PAID editions.
/// Status machine:
///   Pending (created) → AwaitingPayment (Stripe session created) → Active (webhook confirmed)
///   → Consumed (complete-session endpoint atomic consumed — tokens issued)
///   → Failed (checkout expired or reaper) or Abandoned (user chose "Start fresh")
///
/// Security notes:
///   - Ref is NOT the Stripe session ID and is NEVER sent to Stripe (R9).
///   - Single-use consumption via atomic conditional UPDATE (§3.1 / G16).
///   - HmacKey from config (SignupSecurity:HmacKey) — never committed.
///   - Hard-delete cleanup retains audit trail until purged; inherits AuditableEntity<Guid>.
/// </summary>
public class SignupSession : AuditableEntity<Guid>
{
    /// <summary>
    /// Initializes a new <see cref="SignupSession"/> instance for EF Core materialization.
    /// </summary>
    protected SignupSession()
    {
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Creates a new <see cref="SignupSession"/> for tracking a self-service signup flow.
    /// </summary>
    public static SignupSession Create(
        Guid? id = null,
        string sessionRef = "",
        Guid? tenantId = null,
        string email = "",
        Guid editionId = default,
        int billingCycle = 0,
        int currency = 0,
        string defaultLocale = "en",
        SignupSessionStatus status = SignupSessionStatus.Pending,
        DateTime? expiresAt = null,
        DateTime? createdAt = null,
        string? activeCheckoutSessionId = null
    )
    {
        return new SignupSession
        {
            Id = id ?? Guid.NewGuid(),
            Ref = sessionRef,
            TenantId = tenantId,
            Email = email,
            EditionId = editionId,
            BillingCycle = billingCycle,
            Currency = currency,
            DefaultLocale = string.IsNullOrWhiteSpace(defaultLocale) ? "en" : defaultLocale,
            Status = status,
            ExpiresAt = expiresAt ?? DateTime.UtcNow,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            ActiveCheckoutSessionId = activeCheckoutSessionId,
        };
    }

    // ── Identity ──

    /// <summary>
    /// base64url(32 random bytes) + "." + HMAC-SHA256 signature segment.
    /// Used as the signupRef returned to the frontend — single-use, expiry-guarded.
    /// NOT the Stripe Checkout Session ID.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(128)]
    public string Ref { get; set; } = string.Empty;

    /// <summary>
    /// The Identity tenant created during initial tenant provisioning.
    /// Null for the brief window between session creation and tenant creation completion.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// The Entitlements TenantSubscription ID.
    /// Stored opaquely — no FK constraint across module boundaries.
    /// </summary>
    public Guid? SubscriptionId { get; set; }

    // ── Plan Selection (snapshot at creation time) ──

    /// <summary>Email address of the signing-up user.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Edition ID (from Entitlements module) — stored opaquely, no FK.</summary>
    public Guid EditionId { get; set; }

    /// <summary>
    /// Billing cycle requested by the user (maps to Core.Domain.Enums.BillingCycle).
    /// Stored as int for provider compatibility.
    /// </summary>
    public int BillingCycle { get; set; }

    /// <summary>
    /// Currency requested (maps to Core.Domain.Enums.Currency).
    /// Stored as int for provider compatibility.
    /// </summary>
    public int Currency { get; set; }

    /// <summary>
    /// Locale of the user at signup time ("en" | "ar").
    /// Drives ALL webhook-triggered transactional emails for this session.
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string DefaultLocale { get; set; } = "en";

    // ── Lifecycle ──

    /// <summary>Current signup session status.</summary>
    public SignupSessionStatus Status { get; set; } = SignupSessionStatus.Pending;

    /// <summary>
    /// The Stripe Checkout Session ID currently associated with this signup.
    /// The webhook guard checks incoming session IDs against this value (R3).
    /// Null until Stripe session is created.
    /// </summary>
    [AuditRedacted]
    [MaxLength(255)]
    public string? ActiveCheckoutSessionId { get; set; }

    /// <summary>
    /// UTC timestamp when the session ref was atomically consumed.
    /// Set during the atomic conditional UPDATE in complete-session.
    /// </summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>
    /// Session expiry — created + 24 hours (configurable via Signup:PendingTtlHours).
    /// After this, the session is no longer consumable.
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token.
    /// CAS transitions in background jobs use this to prevent double-processing (G9).
    /// </summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
