namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Declarative RLS policy classifications for the Academy, SportsCore, Venue, and WorkManagement modules.
/// </summary>
internal static class RlsSportsAndVenueManifest
{
    public static void Register(RlsManifestBuilder builder)
    {
        // ACADEMY (17 domain entities + 3 shared = 20)
        builder.Strict(
            "Academy",
            "AthleteNumberSequence",
            "AttendanceCorrection",
            "SessionAttendance",
            "TrainingSession",
            "TrainingSessionCoach",
            "TrainingSessionSchedulingFence"
        );
        builder.Hybrid(
            "Academy",
            "AcademyAthlete",
            "AcademyEnrollment",
            "AcademyProgram",
            "AcademySeason",
            "AcademyTenantSport",
            "AcademyTrial",
            "ExternalLocation",
            "GroupMembership",
            "ProgramOffering",
            "TrainingGroup",
            "TrainingGroupCoach"
        );

        // SPORTSCORE (5 domain entities + 3 shared = 8)
        builder.Hybrid(
            "SportsCore",
            "AthleteProfile",
            "AthleteSportParticipation",
            "CoachSportProfile"
        );
        builder.PlatformGlobalWriteFenced("SportsCore", "Sport", "Discipline");

        // VENUE (18 domain entities + 3 shared = 21)
        builder.Hybrid(
            "Venue",
            "AvailabilityCalendar",
            "AvailabilityException",
            "AvailabilityWindow",
            "Blackout",
            "BookingHold",
            "BookingIdempotencyRecord",
            "BookingRequest",
            "BookingStatusHistory",
            "CapacityLedgerEntry",
            "Facility",
            "FacilityResourceProfile",
            "GuestReservationAccess",
            "MaintenanceBlock",
            "Reservation",
            "ResourceCapacityBucket",
            "SchedulableResource",
            "VenueProfile"
        );
        builder.Child(
            "Venue",
            "FacilityResourceUsageType",
            "FacilityResourceProfile",
            "FacilityResourceProfileId",
            notes: "OwnsMany separate-table owned collection of FacilityResourceProfile."
        );

        // WORKMANAGEMENT (1 domain entity + 3 shared = 4)
        builder.Hybrid("WorkManagement", "WorkItem");
    }
}
