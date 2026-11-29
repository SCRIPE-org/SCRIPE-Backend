namespace Hrms.Application.DTOs;

public sealed record EmploymentLifecycleChangeResponse(
    string Id,
    string StaffMemberId,
    string ChangeType,
    DateTime EffectiveDate,
    string? Reason,
    string? Notes,
    string? PreviousSummary,
    string? NewSummary,
    string? PreviousHomeBranchId,
    string? NewHomeBranchId,
    string? PreviousPrimaryDepartmentId,
    string? NewPrimaryDepartmentId,
    string? PreviousJobDefinitionId,
    string? NewJobDefinitionId,
    string? PreviousJobGradeId,
    string? NewJobGradeId,
    string? PreviousDirectManagerId,
    string? NewDirectManagerId,
    DateTime? PreviousEndDate,
    DateTime? NewEndDate,
    DateTime CreatedAt,
    string? CreatedBy,
    IReadOnlyDictionary<string, string?>? Metadata = null
);

public sealed record TransferEmployeeRequest(
    string NewHomeBranchId,
    string? NewPrimaryDepartmentId,
    IReadOnlyList<string>? NewAdditionalDepartmentIds,
    DateTime EffectiveDate,
    string? Reason,
    string? Notes
);

public sealed record ChangeEmployeeJobRequest(
    string? NewJobDefinitionId,
    string? NewJobGradeId,
    string? NewJobTitle,
    DateTime EffectiveDate,
    bool IsPromotion,
    string? Reason,
    string? Notes
);

public sealed record ChangeEmployeeManagerRequest(
    string? NewDirectManagerId,
    DateTime EffectiveDate,
    string? Reason,
    string? Notes
);

public sealed record EvaluateProbationRequest(
    string Outcome,
    DateTime? NewProbationEndDate,
    string? Notes
);

public sealed record TerminateEmploymentRequest(
    DateTime EndDate,
    string TerminationReason,
    string? TerminationNotes
);
