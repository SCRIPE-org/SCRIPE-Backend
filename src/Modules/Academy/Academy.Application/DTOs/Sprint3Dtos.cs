using Academy.Domain.Enums;

namespace Academy.Application.DTOs;

public sealed record TrialDto(
    Guid Id,
    Guid AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    Guid OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    DateOnly ScheduledDate,
    string? ScheduledTime,
    string Status,
    Guid? EvaluatingCoachId,
    string? TechnicalRecommendation,
    string? RecommendedLevel,
    int? TechnicalScore,
    string? TechnicalNotes,
    DateTimeOffset? EvaluatedAt,
    string? AdminDecisionNotes,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateOnly? AthleteDateOfBirth = null,
    int? AthleteCalculatedAge = null,
    string? AthleteGender = null,
    string? AthletePrimarySport = null,
    decimal? OverallScore = null,
    string? RubricBreakdownJson = null
);

public sealed record RubricCriterionScoreDto(
    string Key,
    string? LabelEn,
    string? LabelAr,
    decimal WeightPercent,
    decimal Score
);

public sealed record EnrollmentDto(
    Guid Id,
    Guid AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    Guid OfferingId,
    string? OfferingNameEn,
    string? OfferingNameAr,
    DateOnly EnrollmentDate,
    string Status,
    Guid? CatalogPriceId,
    decimal PriceAmount,
    string PriceCurrency,
    string BillingStatus,
    string? FinanceInvoiceReference,
    string? Notes,
    Guid? PayerPartyId = null,
    Guid? TrialId = null,
    DateOnly? AthleteDateOfBirth = null,
    int? AthleteExactAge = null,
    int? AthleteCompetitionAge = null,
    bool IsAgeOverride = false
);
