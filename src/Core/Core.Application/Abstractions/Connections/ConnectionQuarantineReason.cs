namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Reason a multi-account or historical connection resolution was quarantined instead of
/// falling back to an unsafe default.
/// </summary>
public enum ConnectionQuarantineReason
{
    /// <summary>Multiple active accounts matched without explicit selection or unique default.</summary>
    AmbiguousMultipleAccounts = 0,

    /// <summary>Multiple active connections claimed the tenant default flag.</summary>
    MultipleTenantDefaults = 1,

    /// <summary>Pinned operation external account no longer matches the bound connection account.</summary>
    HistoricalAccountMismatch = 2,

    /// <summary>Pinned operation connection is missing, inactive, unverified, or revoked.</summary>
    HistoricalBindingUnavailable = 3,

    /// <summary>Caller requested an explicit or mismatched override conflicting with policy or pin.</summary>
    UnauthorizedFallbackAttempt = 4,
}
