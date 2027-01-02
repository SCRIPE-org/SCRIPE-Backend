namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Distinguishes fresh connection resolution from historical pinned-operation resolution
/// (such as retries, refunds, or reconciliation) per CON-DEC-05.
/// </summary>
public enum ConnectionResolutionMode
{
    /// <summary>Resolves a connection for a brand-new authorized operation.</summary>
    NewOperation = 0,

    /// <summary>
    /// Resolves strictly against the original pinned connection and external account for a
    /// prior operation; changes to tenant defaults apply prospectively only.
    /// </summary>
    HistoricalPinnedOperation = 1,
}
