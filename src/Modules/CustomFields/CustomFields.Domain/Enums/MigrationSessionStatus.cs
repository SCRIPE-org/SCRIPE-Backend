namespace CustomFields.Domain.Enums;

/// <summary>
/// Status lifecycle of a background custom field ciphertext rewrap migration session.
/// </summary>
public enum MigrationSessionStatus
{
    /// <summary>Migration scheduled and awaiting background worker execution.</summary>
    Pending = 0,

    /// <summary>Migration actively processing batches of encrypted records.</summary>
    Running = 1,

    /// <summary>All targeted records have been upgraded to the active key version successfully.</summary>
    Completed = 2,

    /// <summary>Migration encountered an unrecoverable failure or exceeded error threshold.</summary>
    Failed = 3,

    /// <summary>Migration was cancelled cooperatively by an operator or system signal.</summary>
    Cancelled = 4,
}
