using Academy.Application.DTOs;
using Academy.Domain.Entities;

namespace Academy.Application.Services;

public sealed partial class TrainingSessionService
{
    private static void ApplySchedule(
        TrainingSession session,
        TrainingSessionSchedule request,
        ResolvedSchedule resolved
    )
    {
        session.GroupId = resolved.Group.Id;
        session.GroupNameEn = resolved.Group.NameEn;
        session.GroupNameAr = resolved.Group.NameAr;
        session.OfferingId = resolved.Offering.Id;
        session.OfferingNameEn = resolved.Offering.NameEn;
        session.OfferingNameAr = resolved.Offering.NameAr;
        session.BranchId = resolved.Offering.BranchId;
        session.StartUtc = request.StartUtc;
        session.EndUtc = request.EndUtc;
        session.TimeZoneId = resolved.TimeZoneId;
        session.OccurrenceDate = resolved.OccurrenceDate;
        session.ObjectivesEn = Clean(request.ObjectivesEn);
        session.ObjectivesAr = Clean(request.ObjectivesAr);
        session.LocationMode = request.LocationMode;
        session.ExternalLocationId = resolved.Location.Id;
        session.LocationNameEn = resolved.Location.NameEn;
        session.LocationNameAr = resolved.Location.NameAr;
        session.PartnerReservationReference = Clean(request.PartnerReservationReference);
    }
}
