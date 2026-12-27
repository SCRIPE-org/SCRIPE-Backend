using Academy.Domain.Enums;
using Core.Domain.Enums;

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
    string? UserDecisionNotes,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateOnly? AthleteDateOfBirth = null,
    int? AthleteCalculatedAge = null,
    string? AthleteGender = null,
    string? AthletePrimarySport = null,
    decimal? OverallScore = null,
    string? RubricBreakdownJson = null,
    Guid? SportId = null,
    string? SportCode = null
);

public sealed record RubricCriterionScoreDto(
    string Key,
    string? LabelEn,
    string? LabelAr,
    decimal WeightPercent,
    decimal Score
);

public sealed record TrialRubricCriterionDto(
    string Key,
    string LabelEn,
    string LabelAr,
    decimal WeightPercent
);

public sealed record TrialRubricDto(
    string? SportId,
    string? SportCode,
    int SchemaVersion,
    IReadOnlyList<TrialRubricCriterionDto> Criteria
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
    Guid? PayerContactId = null,
    Guid? TrialId = null,
    DateOnly? AthleteDateOfBirth = null,
    int? AthleteExactAge = null,
    int? AthleteCompetitionAge = null,
    bool IsAgeOverride = false,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null,
    DateTime? ExternalSettlementConfirmedAtUtc = null
);
