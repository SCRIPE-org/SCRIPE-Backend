using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record CompensationComponentResponse(
    string Id,
    string StaffMemberId,
    CompensationComponentCategory Category,
    CompensationComponentFrequency Frequency,
    string Title,
    string? Code,
    decimal? Amount,
    string Currency,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsTaxable,
    bool IsSubjectToSocialInsurance,
    CompensationComponentStatus Status,
    string? CancellationReason,
    DateTime? CancelledAt,
    string? CancelledByUserId,
    DateTime CreatedAt
);

public sealed record CreateCompensationComponentRequest(
    string StaffMemberId,
    CompensationComponentCategory Category,
    CompensationComponentFrequency Frequency,
    string Title,
    string? Code = null,
    decimal Amount = 0,
    string Currency = "EGP",
    DateOnly EffectiveFrom = default,
    DateOnly? EffectiveTo = null,
    bool IsTaxable = false,
    bool IsSubjectToSocialInsurance = false
);

public sealed record UpdateCompensationComponentRequest(
    string Title,
    string? Code,
    decimal Amount,
    string Currency,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsTaxable,
    bool IsSubjectToSocialInsurance,
    CompensationComponentStatus Status,
    CompensationComponentCategory? Category = null,
    CompensationComponentFrequency? Frequency = null
);

public sealed record ReviseCompensationComponentRequest(
    decimal Amount,
    string Currency,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    string? Title = null,
    string? Code = null,
    CompensationComponentCategory? Category = null,
    CompensationComponentFrequency? Frequency = null,
    bool? IsTaxable = null,
    bool? IsSubjectToSocialInsurance = null,
    string? RevisionReason = null
);

public sealed record CancelCompensationComponentRequest(
    string CancellationReason
);

public sealed record CompensationComponentsSummaryResponse(
    string StaffMemberId,
    decimal? TotalAllowances,
    decimal? TotalBonuses,
    decimal? TotalCommissions,
    decimal? TotalDeductions,
    string Currency,
    IReadOnlyList<CompensationComponentResponse> Items
);

