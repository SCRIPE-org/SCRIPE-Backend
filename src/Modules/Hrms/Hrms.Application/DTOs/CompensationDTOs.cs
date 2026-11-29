using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record CompensationRecordResponse(
    string Id,
    string StaffMemberId,
    WageBasis WageBasis,
    decimal? BaseRate,
    string Currency,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? SourceContractId,
    string? SourceContractNumber,
    string? ChangeReason,
    string? Notes,
    bool IsActive,
    DateTime CreatedAt
);

public sealed record StaffCompensationSummaryResponse(
    string StaffMemberId,
    string StaffName,
    CompensationRecordResponse? ActiveRate,
    string Source,
    IReadOnlyList<CompensationRecordResponse> History
);

public sealed record RegisterCompensationRequest(
    string StaffMemberId,
    WageBasis WageBasis,
    decimal BaseRate,
    string Currency = "EGP",
    DateOnly EffectiveFrom = default,
    DateOnly? EffectiveTo = null,
    string? SourceContractId = null,
    string? ChangeReason = null,
    string? Notes = null
);

public sealed record UpdateCompensationRequest(
    WageBasis WageBasis,
    decimal BaseRate,
    string Currency = "EGP",
    DateOnly EffectiveFrom = default,
    DateOnly? EffectiveTo = null,
    string? ChangeReason = null,
    string? Notes = null,
    bool IsActive = true
);

