namespace Core.Domain.Enums;

/// <summary>
/// Action to take when a retention policy expires.
/// </summary>
public enum RetentionAction
{
    /// <summary>Move to read-only archive storage.</summary>
    Archive = 0,

    /// <summary>Replace PII with anonymized/hashed data, keep record structure.</summary>
    Anonymize = 1,

    /// <summary>Permanently delete the record (irreversible).</summary>
    HardDelete = 2,
}

/// <summary>
/// Status of a Data Subject Request (GDPR Article 17).
/// Linear workflow: Pending → Verifying → Scanning → Reviewing → Executing → Complete.
/// </summary>
public enum DsrStatus
{
    /// <summary>Request received, awaiting identity verification.</summary>
    Pending = 0,

    /// <summary>Identity verification email sent, awaiting confirmation.</summary>
    Verifying = 1,

    /// <summary>Scanning all modules for PII associated with the data subject.</summary>
    Scanning = 2,

    /// <summary>Scan complete, awaiting admin review and approval.</summary>
    Reviewing = 3,

    /// <summary>Approved, executing anonymization/deletion across modules.</summary>
    Executing = 4,

    /// <summary>All PII processed, confirmation sent to data subject.</summary>
    Complete = 5,

    /// <summary>Request was rejected by admin (with documented reason).</summary>
    Rejected = 6,

    /// <summary>Request was cancelled by the data subject.</summary>
    Cancelled = 7,
}

/// <summary>
/// Type of Data Subject Request.
/// </summary>
public enum DsrType
{
    /// <summary>Right to erasure (GDPR Article 17).</summary>
    Erasure = 0,

    /// <summary>Right to access / data portability (GDPR Article 20).</summary>
    Access = 1,

    /// <summary>Right to rectification (GDPR Article 16).</summary>
    Rectification = 2,
}

/// <summary>
/// Status of a consent record.
/// </summary>
public enum ConsentStatus
{
    /// <summary>User has granted consent for this purpose.</summary>
    Granted = 0,

    /// <summary>User has withdrawn consent (immediate, irrevocable for this version).</summary>
    Withdrawn = 1,

    /// <summary>Consent expired (T&C version changed, re-consent required).</summary>
    Expired = 2,
}
