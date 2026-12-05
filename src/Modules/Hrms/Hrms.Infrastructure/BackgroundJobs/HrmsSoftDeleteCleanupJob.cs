using Core.Infrastructure.BackgroundJobs;
using Hrms.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hrms.Infrastructure.BackgroundJobs;

/// <summary>
/// Soft-delete cleanup job for the Hrms module.
///
/// Automatically discovers all ISoftDeletable entities in HrmsDbContext,
/// sorts them by FK dependencies, and batch-deletes records past the retention period.
///
/// Override PreCleanupAsync() or GetCustomCleanupOrder() if you need
/// module-specific logic (e.g., unlocking guardian flags, custom FK ordering).
///
/// Configuration: "BackgroundJobs:SoftDeleteCleanup" in appsettings.json
/// Default schedule: 3:00 AM daily, 30-day retention, 1000 batch size.
/// </summary>
[JobOwnership("Hrms")]
public class HrmsSoftDeleteCleanupJob : SoftDeleteCleanupJob<HrmsDbContext>
{
    public HrmsSoftDeleteCleanupJob(
        HrmsDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<HrmsSoftDeleteCleanupJob> logger
    )
        : base(context, options, logger) { }

    public override string JobId => "hrms-soft-delete-cleanup";

    /// <summary>
    /// Explicitly excludes StaffMember, EmploymentRecord, EmploymentContract, StaffPersonalRecord,
    /// StaffDocument, and EmploymentLifecycleChange from automated 30-day hard purge.
    /// Employee profiles, employment contracts, personal records, uploaded credentials, and career
    /// history represent statutory, labor, and compliance records that must remain safely soft-deleted
    /// and are never physically purged by automated retention background sweeps.
    /// </summary>
    protected override List<Type>? GetCustomCleanupOrder()
    {
        return
        [
            typeof(Domain.Entities.StaffAvailability),
            typeof(Domain.Entities.StaffCompetency),
            typeof(Domain.Entities.Qualification),
            typeof(Domain.Entities.Certification),
            typeof(Domain.Entities.StaffAssignment),
        ];
    }
}
