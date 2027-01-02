namespace Hrms.Domain.Enums;

public enum EmployeeAdvanceStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Disbursed = 4,
    Repaying = 5,
    Settled = 6,
    Cancelled = 7,
}

public enum AdvanceRepaymentStatus
{
    Scheduled = 0,
    DeductedInPayroll = 1,
    PaidManually = 2,
    Skipped = 3,
    Cancelled = 4,
}

public enum EmployeePenaltyType
{
    WarningOnly = 0,
    FixedAmount = 1,
    DaysDeduction = 2,
}

public enum EmployeePenaltyStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    AppliedInPayroll = 4,
    Waived = 5,
}

public enum EmployeeCustodyStatus
{
    Issued = 0,
    Returned = 1,
    Damaged = 2,
    Lost = 3,
    WrittenOff = 4,
}

public enum PayrollPaymentChannel
{
    BankTransfer = 1,
    Cash = 2,
    MobileWallet = 3,
}

public enum BankPaymentFileFormat
{
    GenericCsv = 1,
    GenericXlsx = 2,
}

public enum BankPaymentBatchStatus
{
    Generated = 1,
    Downloaded = 2,
    Voided = 3,
}

public enum BankPaymentItemValidationStatus
{
    Eligible = 1,
    MissingBankInfo = 2,
    InvalidIban = 3,
    ZeroNetPayable = 4,
}
