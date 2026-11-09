using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for AnalyticsReportPreference — per-admin scheduled report settings.
/// </summary>
public interface IAnalyticsReportPreferenceRepository
{
    /// <summary>Get preference by admin ID.</summary>
    Task<AnalyticsReportPreference?> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Get all preferences matching a specific cadence (for scheduled job).</summary>
    Task<IReadOnlyList<AnalyticsReportPreference>> GetByCadenceAsync(
        ReportCadence cadence,
        CancellationToken ct = default
    );

    /// <summary>Get all preferences that are due for sending.</summary>
    Task<IReadOnlyList<AnalyticsReportPreference>> GetDueForSendingAsync(
        ReportCadence cadence,
        DateTime? lastSentBefore,
        CancellationToken ct = default
    );

    /// <summary>Get all preferences with cadence != None (for scheduled job).</summary>
    Task<IReadOnlyList<AnalyticsReportPreference>> GetAllActiveAsync(
        CancellationToken ct = default
    );

    /// <summary>Add a new preference.</summary>
    Task AddAsync(AnalyticsReportPreference preference, CancellationToken ct = default);

    /// <summary>Update an existing preference.</summary>
    Task UpdateAsync(AnalyticsReportPreference preference, CancellationToken ct = default);
}
