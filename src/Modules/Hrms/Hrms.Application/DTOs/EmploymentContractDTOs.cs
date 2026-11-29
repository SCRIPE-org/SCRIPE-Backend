using System.Text.Json.Serialization;

namespace Hrms.Application.DTOs;

public record EmploymentContractResponse(
    string Id,
    string StaffMemberId,
    string ContractNumber,
    string ContractType,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime? SignedDate,
    string? JobTitle,
    string? JobGradeId,
    string? LegalEmployerName,
    decimal? WorkingHoursPerWeek,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    string? Currency,
    string? DocumentMediaId,
    string? DocumentFileName,
    string? Notes,
    string? PreviousContractId,
    string? AmendmentReason,
    bool IsActive,
    bool ExpiringSoon,
    bool IsExpired,
    DateTime CreatedAt
);

public record CreateEmploymentContractRequest(
    string StaffMemberId,
    string? ContractNumber,
    string ContractType,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime? SignedDate,
    string? JobTitle,
    string? JobGradeId,
    string? LegalEmployerName,
    decimal? WorkingHoursPerWeek,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    string? Currency,
    string? DocumentMediaId,
    string? DocumentFileName,
    string? Notes
);

public record RenewEmploymentContractRequest(
    string PreviousContractId,
    string? ContractNumber,
    string ContractType,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime? SignedDate,
    string? JobTitle,
    string? JobGradeId,
    string? LegalEmployerName,
    decimal? WorkingHoursPerWeek,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    string? Currency,
    string? DocumentMediaId,
    string? DocumentFileName,
    string? Notes,
    string AmendmentReason
);

public record TerminateEmploymentContractRequest(
    DateTime TerminationDate,
    string Reason
);

public record UpdateEmploymentContractDraftRequest(
    string? ContractNumber,
    string? ContractType,
    DateTime? StartDate,
    DateTime? EndDate,
    DateTime? SignedDate,
    string? JobTitle,
    string? JobGradeId,
    string? LegalEmployerName,
    decimal? WorkingHoursPerWeek,
    int? NoticePeriodDays,
    decimal? BaseSalary,
    string? Currency,
    string? DocumentMediaId,
    string? DocumentFileName,
    string? Notes
);
