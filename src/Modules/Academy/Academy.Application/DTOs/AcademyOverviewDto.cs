namespace Academy.Application.DTOs;

/// <summary>
/// Overview response for Academy operations and feature state.
/// Reflects truthful operational metrics and configuration status.
/// </summary>
public sealed record AcademyOverviewResponse(
    bool IsEnabled,
    string? TenantId,
    int? MaxAthletes,
    int? MaxPrograms,
    int? MaxTrainingGroups,
    int ActiveProgramsCount,
    int ActiveOfferingsCount,
    int ActiveEnrollmentsCount,
    int PendingTrialsCount,
    IReadOnlyList<string> ConfiguredFeatures,
    string StatusMessage,
    string SetupStatus = "NotConfigured",
    bool IsConfigured = false,
    int? ActiveEnrolledAthletesCount = null
);
