namespace Academy.Application.DTOs;

/// <summary>
/// Overview response for Academy operations and feature state.
/// </summary>
public sealed record AcademyOverviewResponse(
    bool IsEnabled,
    string? TenantId,
    int MaxAthletes,
    int MaxPrograms,
    int MaxTrainingGroups,
    int ActiveProgramsCount,
    int ActiveOfferingsCount,
    int ActiveEnrollmentsCount,
    int PendingTrialsCount,
    IReadOnlyList<string> ConfiguredFeatures,
    string StatusMessage
);
