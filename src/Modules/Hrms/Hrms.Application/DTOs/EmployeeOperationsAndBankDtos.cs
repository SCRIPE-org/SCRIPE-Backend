using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

// ── Employee Advances ────────────────────────────────────────────────
public sealed record CreateEmployeeAdvanceRequest(
    string StaffMemberId,
    decimal PrincipalAmount,
    int InstallmentCount,
    int FirstDeductionYear,
    int FirstDeductionMonth,
    string Currency = "EGP",
    string? Reason = null
);

public sealed record DisburseEmployeeAdvanceRequest(
    string? DisbursementReference = null,
    string? DisbursementMethod = "BankTransfer"
);

public sealed record RejectEmployeeAdvanceRequest(string Reason);

public sealed record RecordManualRepaymentRequest(decimal Amount, string? Reference = null);

public sealed record EmployeeAdvanceRepaymentDto(
    string Id,
    int InstallmentNumber,
    int DueYear,
    int DueMonth,
    decimal? ScheduledAmount,
    decimal? PaidAmount,
    AdvanceRepaymentStatus Status,
    string? PayrollRunId,
    DateTimeOffset? PaidAtUtc,
    string? Reference
);

public sealed record EmployeeAdvanceDto(
    string Id,
    string AdvanceNumber,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    decimal? PrincipalAmount,
    string Currency,
    int InstallmentCount,
    decimal? InstallmentAmount,
    decimal? RepaidAmount,
    decimal? RemainingBalance,
    int FirstDeductionYear,
    int FirstDeductionMonth,
    string? Reason,
    EmployeeAdvanceStatus Status,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? RejectionReason,
    DateTimeOffset? DisbursedAtUtc,
    string? DisbursementReference,
    string? DisbursementMethod,
    IReadOnlyList<EmployeeAdvanceRepaymentDto> Repayments,
    bool IsRedacted
);

// ── Employee Penalties ───────────────────────────────────────────────
public sealed record CreateEmployeePenaltyRequest(
    string StaffMemberId,
    DateOnly IncidentDate,
    EmployeePenaltyType PenaltyType,
    decimal DaysDeducted,
    decimal Amount,
    string Reason,
    int ApplyYear,
    int ApplyMonth,
    string? PolicyReference = null,
    string Currency = "EGP"
);

public sealed record RejectEmployeePenaltyRequest(string Reason);

public sealed record EmployeePenaltyDto(
    string Id,
    string PenaltyNumber,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    DateOnly IncidentDate,
    EmployeePenaltyType PenaltyType,
    decimal DaysDeducted,
    decimal? Amount,
    string Currency,
    string Reason,
    string? PolicyReference,
    int ApplyYear,
    int ApplyMonth,
    EmployeePenaltyStatus Status,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? RejectionReason,
    string? PayrollRunId,
    bool IsRedacted
);

// ── Employee Custody ─────────────────────────────────────────────────
public sealed record IssueEmployeeCustodyRequest(
    string StaffMemberId,
    string AssetCategory,
    string AssetName,
    string AssetCode,
    string? ProjectId = null,
    string? ConstructionSiteId = null,
    string? SerialNumber = null,
    decimal? EstimatedValue = null,
    DateOnly IssuedDate = default,
    DateOnly? ExpectedReturnDate = null,
    string? ConditionAtIssue = "Good",
    string Currency = "EGP",
    string? Notes = null
);

public sealed record ReturnEmployeeCustodyRequest(
    DateOnly ReturnedDate,
    EmployeeCustodyStatus Outcome = EmployeeCustodyStatus.Returned,
    string? ConditionAtReturn = "Good",
    string? ReturnNotes = null
);

public sealed record EmployeeCustodyDto(
    string Id,
    string CustodyNumber,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    string? ProjectId,
    string? ProjectName,
    string? ConstructionSiteId,
    string? ConstructionSiteName,
    string AssetCategory,
    string AssetName,
    string AssetCode,
    string? SerialNumber,
    decimal? EstimatedValue,
    string Currency,
    DateOnly IssuedDate,
    DateOnly? ExpectedReturnDate,
    string? ConditionAtIssue,
    EmployeeCustodyStatus Status,
    DateOnly? ReturnedDate,
    string? ConditionAtReturn,
    string? ReturnNotes
);

// ── Statutory Compliance Reports ─────────────────────────────────────
public sealed record SocialInsuranceEmployeeRowDto(
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? NationalId,
    string? SocialInsuranceNumber,
    string? BranchName,
    string? DepartmentName,
    bool IsSubjectToSocialInsurance,
    decimal? InsurableWage,
    decimal? EmployeeShare11Pct,
    decimal? EmployerShare1875Pct,
    decimal? TotalContribution2975Pct,
    bool MissingComplianceId
);

public sealed record SocialInsuranceReportDto(
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    int Year,
    int Month,
    int EmployeeCount,
    int MissingComplianceCount,
    decimal? TotalInsurableWages,
    decimal? TotalEmployeeShare,
    decimal? TotalEmployerShare,
    decimal? TotalContribution,
    decimal ReconciliationVariance,
    string Currency,
    bool IsRedacted,
    IReadOnlyList<SocialInsuranceEmployeeRowDto> Rows
);

public sealed record IncomeTaxEmployeeRowDto(
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? NationalId,
    string? TaxId,
    string? BranchName,
    string? DepartmentName,
    decimal? GrossEarnings,
    decimal? AnnualTaxableIncome,
    decimal? IncomeTaxWithholding,
    decimal? MartyrsFund,
    decimal? NetPayable,
    bool MissingTaxId
);

public sealed record IncomeTaxReportDto(
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    int Year,
    int Month,
    int EmployeeCount,
    int MissingTaxIdCount,
    decimal? TotalGrossEarnings,
    decimal? TotalIncomeTaxWithholding,
    decimal? TotalMartyrsFund,
    decimal? TotalNetPayable,
    decimal ReconciliationVariance,
    string Currency,
    bool IsRedacted,
    IReadOnlyList<IncomeTaxEmployeeRowDto> Rows
);

// ── Bank Payroll Payment Files ───────────────────────────────────────
public sealed record GenerateBankPaymentBatchRequest(
    string PayrollRunId,
    BankPaymentFileFormat Format = BankPaymentFileFormat.GenericCsv
);

public sealed record VoidBankPaymentBatchRequest(string Reason);

public sealed record PayrollBankPaymentItemDto(
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    PayrollPaymentChannel PaymentChannel,
    string? BankName,
    string? BankBranchCode,
    string? MaskedAccountNumber,
    string? MaskedIban,
    string? AccountHolderName,
    decimal? NetPayableAmount,
    string Currency,
    BankPaymentItemValidationStatus ValidationStatus,
    string? ValidationMessage
);

public sealed record PayrollBankPaymentPreviewDto(
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    int TotalEmployeesCount,
    int EligibleCount,
    int ExcludedCount,
    decimal? TotalEligibleNetAmount,
    string Currency,
    bool HasExistingActiveBatch,
    string FormatDisclaimer,
    bool IsRedacted,
    IReadOnlyList<PayrollBankPaymentItemDto> Items
);

public sealed record PayrollBankPaymentBatchDto(
    string Id,
    string BatchNumber,
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    BankPaymentFileFormat Format,
    BankPaymentBatchStatus Status,
    int TotalEmployeesCount,
    int EligibleCount,
    int ExcludedCount,
    decimal? TotalNetAmount,
    string Currency,
    DateTimeOffset GeneratedAtUtc,
    string? GeneratedBy,
    int DownloadCount,
    DateTimeOffset? LastDownloadedAtUtc,
    string? VoidReason,
    string FormatDisclaimer,
    bool IsRedacted
);

public sealed record PayrollBankPaymentBatchDetailDto(
    PayrollBankPaymentBatchDto Batch,
    IReadOnlyList<PayrollBankPaymentItemDto> Items
);
