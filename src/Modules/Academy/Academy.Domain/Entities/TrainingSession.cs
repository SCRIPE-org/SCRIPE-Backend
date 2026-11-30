using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>A single Academy delivery occurrence, independent of Venue booking lifecycle.</summary>
public sealed class TrainingSession
    : AuditableEntity<Guid>,
        ITenantAwareEntity,
        IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid GroupId { get; set; }
    public Guid OfferingId { get; set; }
    public Guid BranchId { get; set; }
    public string GroupNameEn { get; set; } = string.Empty;
    public string GroupNameAr { get; set; } = string.Empty;
    public string OfferingNameEn { get; set; } = string.Empty;
    public string OfferingNameAr { get; set; } = string.Empty;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public string TimeZoneId { get; set; } = string.Empty;

    // Effective local date is frozen with the schedule for later historical roster calculations.
    public DateOnly OccurrenceDate { get; set; }

    [AuditRedacted]
    public string? ObjectivesEn { get; set; }

    [AuditRedacted]
    public string? ObjectivesAr { get; set; }
    public TrainingSessionLocationMode LocationMode { get; set; }
    public Guid? ExternalLocationId { get; set; }
    public string? LocationNameEn { get; set; }
    public string? LocationNameAr { get; set; }

    [AuditRedacted]
    public string? PartnerReservationReference { get; set; }
    public Guid? VenueReservationId { get; set; }
    public TrainingSessionStatus Status { get; private set; } = TrainingSessionStatus.Scheduled;

    [AuditRedacted]
    public string? CancellationReason { get; private set; }
    public byte[]? RowVersion { get; private set; }

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    public static bool CanTransition(TrainingSessionStatus current, TrainingSessionStatus next) =>
        (current, next)
            is
                (
                    TrainingSessionStatus.Scheduled,
                    TrainingSessionStatus.InProgress
                        or TrainingSessionStatus.Cancelled
                )
                or
                (TrainingSessionStatus.InProgress, TrainingSessionStatus.Completed);

    public bool TryTransition(TrainingSessionStatus next, string? cancellationReason)
    {
        if (
            !CanTransition(Status, next)
            || (
                next == TrainingSessionStatus.Cancelled
                && string.IsNullOrWhiteSpace(cancellationReason)
            )
        )
            return false;

        Status = next;
        CancellationReason = cancellationReason;
        return true;
    }
}
