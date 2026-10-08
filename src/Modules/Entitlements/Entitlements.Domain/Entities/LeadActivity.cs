
// FENCE: Future CRM/Leads
namespace Entitlements.Domain.Entities;

/// <summary>
/// Immutable audit event for a platform lead.
///
/// Every status change, note addition, assignment, and conversion
/// is recorded here as an append-only row. Never update or delete
/// activity rows â€” they are the permanent audit trail of the lead lifecycle.
///
/// Actor: the ID of the admin who performed the action.
///        Null = system-generated (e.g. auto-close by background job).
/// </summary>
public class LeadActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // â”€â”€ Parent Lead â”€â”€
    public Guid LeadId { get; set; }
    public virtual PlatformLead Lead { get; set; } = default!;

    // â”€â”€ Event â”€â”€

    /// <summary>Discriminator: what type of event this is.</summary>
    public LeadActivityType Type { get; set; }

    /// <summary>Human-readable summary (EN) stored at write-time so it never drifts.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Optional admin note or auto-generated system note.</summary>
    public string? Note { get; set; }

    // â”€â”€ Status Transition â”€â”€

    /// <summary>Status before this event. Null for non-status events.</summary>
    public LeadStatus? FromStatus { get; set; }

    /// <summary>Status after this event. Null for non-status events.</summary>
    public LeadStatus? ToStatus { get; set; }

    // â”€â”€ Actor / Timestamps â”€â”€

    /// <summary>Encrypted ID of the admin who triggered the event. Null = system.</summary>
    public string? ActorAdminId { get; set; }

    /// <summary>Display name of the actor stored at write-time.</summary>
    public string? ActorName { get; set; }

    /// <summary>UTC timestamp of the event.</summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Type of lead activity event.</summary>
/// <summary>
/// Represents the LeadActivityType type.
/// </summary>
public enum LeadActivityType
{
    /// <summary>Lead was first submitted (system event).</summary>
    Submitted = 1,

    /// <summary>Status was changed by an admin.</summary>
    StatusChanged = 2,

    /// <summary>Internal note was added by an admin.</summary>
    NoteAdded = 3,

    /// <summary>Lead was assigned to or reassigned to a different admin.</summary>
    Assigned = 4,

    /// <summary>Lead was converted into a live tenant.</summary>
    Converted = 5,

    /// <summary>Lead was soft-deleted / closed.</summary>
    Closed = 6,

    /// <summary>An email was sent to the lead by a sales admin.</summary>
    EmailSent = 7,
}
