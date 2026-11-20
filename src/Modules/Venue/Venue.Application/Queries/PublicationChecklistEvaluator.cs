using Core.Application.Abstractions;
using Core.Application.Localization;
using Venue.Domain.Entities;

namespace Venue.Application.Queries;

/// <summary>
/// Evaluates every Slice A publication prerequisite for a schedulable resource all at once
/// (not fail-fast), shared by the read-only checklist query and the Publish command handler so
/// both apply identically the same rules.
/// </summary>
public static class PublicationChecklistEvaluator
{
    /// <summary>
    /// Evaluates all Slice A publication prerequisites for the specified resource and returns a checklist report.
    /// </summary>
    public static PublicationChecklistReport Evaluate(
        SchedulableResource resource,
        FacilityResourceProfileSummary? profileSummary,
        bool hasNonArchivedChildren,
        bool hasUsableAvailabilityCalendar,
        ILocalizer l
    )
    {
        var blockers = new List<PublicationBlocker>();

        if (resource.ArchivedAtUtc.HasValue)
        {
            blockers.Add(
                new PublicationBlocker(
                    PublicationBlockerCodes.ResourceArchived,
                    l["publicationChecklist.resourceArchived"]
                )
            );
        }

        if (profileSummary is null || !profileSummary.IsOperationallyReady)
        {
            blockers.Add(
                new PublicationBlocker(
                    PublicationBlockerCodes.ProfileNotOperational,
                    l["publicationChecklist.profileNotOperational"]
                )
            );
        }
        else
        {
            if (!profileSummary.HasOperatingPolicy)
            {
                blockers.Add(
                    new PublicationBlocker(
                        PublicationBlockerCodes.ProfileMissingOperatingPolicy,
                        l["publicationChecklist.profileMissingOperatingPolicy"]
                    )
                );
            }

            if (profileSummary.UsageTypeCount == 0)
            {
                blockers.Add(
                    new PublicationBlocker(
                        PublicationBlockerCodes.ProfileMissingUsageTypes,
                        l["publicationChecklist.profileMissingUsageTypes"]
                    )
                );
            }
        }

        if (resource.IsComposite)
        {
            if (!hasNonArchivedChildren)
            {
                blockers.Add(
                    new PublicationBlocker(
                        PublicationBlockerCodes.CompositeMissingChildren,
                        l["publicationChecklist.compositeMissingChildren"]
                    )
                );
            }
        }
        else if (
            resource.Capacity is null
            || resource.Capacity.MaxConcurrentUsage < 1
            || resource.UnitCount < 1
        )
        {
            blockers.Add(
                new PublicationBlocker(
                    PublicationBlockerCodes.CapacityPolicyInvalid,
                    l["publicationChecklist.capacityPolicyInvalid"]
                )
            );
        }

        if (!resource.IsComposite && !hasUsableAvailabilityCalendar)
        {
            blockers.Add(
                new PublicationBlocker(
                    PublicationBlockerCodes.AvailabilityCalendarMissing,
                    l["publicationChecklist.availabilityCalendarMissing"]
                )
            );
        }

        return new PublicationChecklistReport(blockers.Count == 0, blockers);
    }
}
