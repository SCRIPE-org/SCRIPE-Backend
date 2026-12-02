namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>
/// Outcome of attempting to expire a single elapsed booking hold.
/// </summary>
public enum ExpiryOutcome
{
    /// <summary>Hold expired; capacity and (best-effort) quota released.</summary>
    Expired = 0,

    /// <summary>Hold CAS affected 0 rows — already converted, released, or expired concurrently.</summary>
    AlreadyResolved = 1,

    /// <summary>Hold CAS succeeded, but a bucket's version was stale — abandoned, will retry next run.</summary>
    BucketContention = 2,

    /// <summary>A genuine data anomaly (missing bucket) or unexpected exception — abandoned, logged as an error.</summary>
    Anomaly = 3,
}
