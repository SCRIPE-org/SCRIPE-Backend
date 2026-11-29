using System.ComponentModel.DataAnnotations;
using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record CandidateListResponse(
    string Id,
    string CandidateCode,
    string FullName,
    string? Email,
    string? Phone,
    string? JobDefinitionId,
    string? JobDefinitionTitle,
    string? AppliedJobTitle,
    string? JobGradeId,
    string? JobGradeLabel,
    string? IntendedBranchId,
    string? IntendedBranchName,
    string? IntendedDepartmentId,
    string? IntendedDepartmentName,
    string? IntendedDepartmentNameEn,
    string? IntendedDepartmentNameAr,
    DateTime ApplicationDate,
    string? Source,
    CandidateStatus Status,
    string? DecisionReason,
    string? ConvertedStaffMemberId,
    string? ConvertedEmployeeCode,
    DateTime? ConvertedAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes = null
);

public sealed record CandidateResponse(
    string Id,
    string CandidateCode,
    string FullName,
    string? Email,
    string? Phone,
    string? JobDefinitionId,
    string? JobDefinitionTitle,
    string? AppliedJobTitle,
    string? JobGradeId,
    string? JobGradeLabel,
    string? IntendedBranchId,
    string? IntendedBranchName,
    string? IntendedDepartmentId,
    string? IntendedDepartmentName,
    string? IntendedDepartmentNameEn,
    string? IntendedDepartmentNameAr,
    DateTime ApplicationDate,
    string? Source,
    CandidateStatus Status,
    string? DecisionReason,
    string? Notes,
    string? ConvertedStaffMemberId,
    string? ConvertedEmployeeCode,
    DateTime? ConvertedAt,
    string? ConvertedByUserId,
    byte[]? RowVersion,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    IReadOnlyList<CandidateInterviewResponse> Interviews,
    IReadOnlyList<CandidateDocumentResponse> Documents,
    IReadOnlyList<CandidateActivityResponse> History
);

public sealed record CandidateInterviewResponse(
    string Id,
    string CandidateId,
    int RoundNumber,
    InterviewType InterviewType,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    string? InterviewerStaffMemberId,
    string InterviewerName,
    string? LocationOrLink,
    InterviewStatus Status,
    int? Score,
    InterviewRecommendation Recommendation,
    string? Notes,
    string? EvaluationSummary,
    DateTime? RescheduledFromUtc,
    string? CancellationReason,
    DateTime CreatedAt,
    string? RescheduleReason = null
);

public sealed record CandidateDocumentResponse(
    string Id,
    string CandidateId,
    CandidateDocumentType DocumentType,
    string Title,
    string DocumentMediaId,
    string FileName,
    long? FileSize,
    string? MimeType,
    string? Notes,
    DateTime CreatedAt
);

public sealed record CandidateDocumentDownloadSessionResponse(
    string SessionId,
    string DownloadUrl,
    DateTime ExpiresAt
);

public sealed record CandidateActivityResponse(
    string Id,
    string CandidateId,
    string ActivityType,
    CandidateStatus? PreviousStatus,
    CandidateStatus? NewStatus,
    string Summary,
    string? Details,
    string? PerformedByUserId,
    string? PerformedByName,
    DateTime OccurredAtUtc,
    IReadOnlyDictionary<string, string?>? Metadata = null
);

public sealed record ConvertCandidateToEmployeeResponse(
    string CandidateId,
    string StaffMemberId,
    string EmployeeCode,
    DateTime HireDate,
    string LifecycleStatus
);

public sealed class CreateCandidateRequest
{
    [Required]
    [MaxLength(300)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(320)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    public string? JobDefinitionId { get; set; }

    [MaxLength(200)]
    public string? AppliedJobTitle { get; set; }

    public string? JobGradeId { get; set; }

    public string? IntendedBranchId { get; set; }

    public string? IntendedDepartmentId { get; set; }

    public DateTime? ApplicationDate { get; set; }

    [MaxLength(100)]
    public string? Source { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }
}

public sealed class UpdateCandidateRequest
{
    [Required]
    [MaxLength(300)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(320)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    public string? JobDefinitionId { get; set; }

    [MaxLength(200)]
    public string? AppliedJobTitle { get; set; }

    public string? JobGradeId { get; set; }

    public string? IntendedBranchId { get; set; }

    public string? IntendedDepartmentId { get; set; }

    public DateTime? ApplicationDate { get; set; }

    [MaxLength(100)]
    public string? Source { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    public byte[]? RowVersion { get; set; }
}

public sealed record ChangeCandidateStatusRequest(
    CandidateStatus Status,
    string? DecisionReason = null,
    string? Notes = null
);

public sealed record ScheduleCandidateInterviewRequest(
    InterviewType InterviewType,
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    string? InterviewerStaffMemberId = null,
    string? InterviewerName = null,
    string? LocationOrLink = null,
    string? Notes = null
);

public sealed record RescheduleCandidateInterviewRequest(
    DateTime ScheduledStartUtc,
    DateTime ScheduledEndUtc,
    string? LocationOrLink = null,
    string? Notes = null,
    string? Reason = null
);

public sealed record CancelCandidateInterviewRequest(
    string? Reason = null
);

public sealed record EvaluateCandidateInterviewRequest(
    int Score,
    InterviewRecommendation Recommendation,
    string? EvaluationSummary = null,
    string? Notes = null
);

public sealed class ConvertCandidateToEmployeeRequest
{
    [MaxLength(50)]
    public string? EmployeeCode { get; set; }

    [MaxLength(300)]
    public string? FullName { get; set; }

    [MaxLength(200)]
    public string? FirstName { get; set; }

    [MaxLength(200)]
    public string? LastName { get; set; }

    [MaxLength(320)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(200)]
    public string? JobTitle { get; set; }

    public DateTime? HireDate { get; set; }

    public string? HomeBranchId { get; set; }

    public string? PrimaryDepartmentId { get; set; }

    public List<string>? AdditionalDepartmentIds { get; set; }

    public string? JobDefinitionId { get; set; }

    public string? JobGradeId { get; set; }

    public string? DirectManagerId { get; set; }

    public DateTime? ProbationStartDate { get; set; }

    public DateTime? ProbationEndDate { get; set; }

    public bool IsActive { get; set; } = true;
}
