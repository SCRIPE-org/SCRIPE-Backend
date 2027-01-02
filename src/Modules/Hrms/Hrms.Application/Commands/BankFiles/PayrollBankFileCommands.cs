using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.BankFiles;

public static class BankPaymentFileConstants
{
    public const string GenericFormatDisclaimer =
        "Generic Payroll Bank Payment File (CSV/XLSX). No proprietary bank-specific format (e.g., CIB/NBE/QNB/Banque Misr/WPS SIF) has been certified; review and map columns to your bank's upload template before submission.";
}

internal static class BankPaymentDtoMapper
{
    public static (BankPaymentItemValidationStatus Status, string? Message) ValidateBankItem(
        StaffPersonalRecord? pr,
        decimal netPayable
    )
    {
        if (netPayable <= 0m)
            return (BankPaymentItemValidationStatus.ZeroNetPayable, "Net payable is zero or negative.");

        if (pr is not null && pr.PaymentChannel == PayrollPaymentChannel.Cash)
            return (BankPaymentItemValidationStatus.Eligible, "Cash disbursement channel.");

        if (pr is null || (string.IsNullOrWhiteSpace(pr.Iban) && string.IsNullOrWhiteSpace(pr.BankAccountNumber)))
            return (BankPaymentItemValidationStatus.MissingBankInfo, "Missing bank account number or IBAN.");

        if (!string.IsNullOrWhiteSpace(pr.Iban))
        {
            var normalized = pr.Iban.Replace(" ", "").Trim().ToUpperInvariant();
            if (normalized.Length < 15 || normalized.Length > 34 || !normalized.All(char.IsLetterOrDigit))
                return (BankPaymentItemValidationStatus.InvalidIban, "IBAN format is invalid.");
        }

        return (BankPaymentItemValidationStatus.Eligible, null);
    }

    public static PayrollBankPaymentBatchDto ToDto(
        PayrollBankPaymentBatch b,
        IIdEncryptionService enc,
        bool canView
    ) =>
        new(
            enc.Encrypt(b.Id),
            b.BatchNumber,
            enc.Encrypt(b.PayrollRunId),
            b.PayrollRun?.RunNumber ?? string.Empty,
            b.PayrollPeriod?.Name ?? string.Empty,
            b.Format,
            b.Status,
            b.TotalEmployeesCount,
            b.EligibleCount,
            b.ExcludedCount,
            canView ? b.TotalNetAmount : null,
            b.Currency,
            b.GeneratedAtUtc,
            b.GeneratedBy,
            b.DownloadCount,
            b.LastDownloadedAtUtc,
            b.VoidReason,
            BankPaymentFileConstants.GenericFormatDisclaimer,
            !canView
        );

    public static PayrollBankPaymentBatchDetailDto ToDetail(
        PayrollBankPaymentBatch b,
        IIdEncryptionService enc,
        bool canView
    ) =>
        new(
            ToDto(b, enc, canView),
            b.Items
                .Where(i => !i.IsDeleted)
                .OrderBy(i => i.EmployeeCode)
                .Select(i => new PayrollBankPaymentItemDto(
                    enc.Encrypt(i.StaffMemberId),
                    i.EmployeeCode,
                    i.EmployeeName,
                    i.PaymentChannel,
                    i.BankName,
                    i.BankBranchCode,
                    i.MaskedAccountNumber,
                    i.MaskedIban,
                    canView ? i.AccountHolderName : null,
                    canView ? i.NetPayableAmount : null,
                    i.Currency,
                    i.ValidationStatus,
                    i.ValidationMessage
                ))
                .ToList()
        );
}

public sealed record GeneratePayrollBankPaymentBatchCommand(
    GenerateBankPaymentBatchRequest Request
) : ICommand<PayrollBankPaymentBatchDetailDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class GeneratePayrollBankPaymentBatchCommandHandler(
    IPayrollBankPaymentRepository bankRepo,
    IPayrollRunRepository runRepo,
    IStaffPersonalRecordRepository personalRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GeneratePayrollBankPaymentBatchCommand, Result<PayrollBankPaymentBatchDetailDto>>
{
    public async Task<Result<PayrollBankPaymentBatchDetailDto>> Handle(
        GeneratePayrollBankPaymentBatchCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;

        var runId = enc.TryDecrypt(command.Request.PayrollRunId);
        if (!runId.HasValue) return Error.Validation("InvalidRunId", "Invalid payroll run ID.");

        var run = await runRepo.GetByIdAsync(runId.Value, ct);
        if (run is null || run.TenantId != tenantId)
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        if (run.Status != PayrollRunStatus.Finalized)
            return Error.Conflict("RunNotFinalized", "Bank payment files can only be generated from finalized payroll runs.");

        if (await bankRepo.GetActiveBatchByPayrollRunIdAsync(run.Id, ct) is not null)
            return Error.Conflict(
                "ActiveBankBatchExists",
                "An active bank payment batch already exists for this payroll run. Void it first before regenerating."
            );

        var employees = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        var batchId = Guid.NewGuid();
        var items = new List<PayrollBankPaymentItem>(employees.Count);
        int eligible = 0, excluded = 0;
        decimal totalNet = 0m;

        foreach (var e in employees.OrderBy(x => x.StaffMember?.EmployeeCode))
        {
            var pr = await personalRepo.GetByStaffMemberIdAsync(e.StaffMemberId, ct);
            var (status, message) = BankPaymentDtoMapper.ValidateBankItem(pr, e.NetPayable);
            if (status == BankPaymentItemValidationStatus.Eligible)
            {
                eligible++;
                totalNet += e.NetPayable;
            }
            else
            {
                excluded++;
            }

            items.Add(new PayrollBankPaymentItem
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                BatchId = batchId,
                StaffMemberId = e.StaffMemberId,
                EmployeeCode = e.StaffMember?.EmployeeCode ?? string.Empty,
                EmployeeName = e.StaffMember?.DisplayName ?? string.Empty,
                PaymentChannel = pr?.PaymentChannel ?? PayrollPaymentChannel.BankTransfer,
                BankName = pr?.BankName,
                BankBranchCode = pr?.BankBranchCode,
                MaskedAccountNumber = PersonalRecordMaskingHelper.MaskIdentifier(pr?.BankAccountNumber),
                MaskedIban = PersonalRecordMaskingHelper.MaskIdentifier(pr?.Iban),
                AccountHolderName = pr?.BankAccountHolderName ?? e.StaffMember?.DisplayName,
                NetPayableAmount = e.NetPayable,
                Currency = "EGP",
                ValidationStatus = status,
                ValidationMessage = message,
            });
        }

        var count = await bankRepo.GetBatchCountAsync(ct);
        var batch = new PayrollBankPaymentBatch
        {
            Id = batchId,
            TenantId = tenantId,
            BatchNumber = $"BPF-{DateTime.UtcNow.Year}-{count + 1:D4}",
            PayrollRunId = run.Id,
            PayrollPeriodId = run.PayrollPeriodId,
            Format = command.Request.Format,
            Status = BankPaymentBatchStatus.Generated,
            TotalEmployeesCount = employees.Count,
            EligibleCount = eligible,
            ExcludedCount = excluded,
            TotalNetAmount = totalNet,
            Currency = "EGP",
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            GeneratedBy = currentUser.Username ?? currentUser.Id?.ToString() ?? "Authorized",
            Items = items,
        };

        await bankRepo.AddBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);

        var loaded = await bankRepo.GetBatchByIdAsync(batch.Id, ct) ?? batch;
        return BankPaymentDtoMapper.ToDetail(loaded, enc, true);
    }
}

public sealed record VoidPayrollBankPaymentBatchCommand(string Id, VoidBankPaymentBatchRequest Request)
    : ICommand<PayrollBankPaymentBatchDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class VoidPayrollBankPaymentBatchCommandHandler(
    IPayrollBankPaymentRepository bankRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<VoidPayrollBankPaymentBatchCommand, Result<PayrollBankPaymentBatchDto>>
{
    public async Task<Result<PayrollBankPaymentBatchDto>> Handle(
        VoidPayrollBankPaymentBatchCommand command,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            return Error.Validation("ReasonRequired", "A reason is required to void a bank payment batch.");
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidBatchId", "Invalid batch ID.");
        var batch = await bankRepo.GetBatchByIdAsync(id.Value, ct);
        if (batch is null || batch.TenantId != currentUser.TenantId)
            return Error.NotFound("BatchNotFound", "Bank payment batch not found.");
        if (batch.Status == BankPaymentBatchStatus.Voided)
            return Error.Conflict("AlreadyVoided", "Batch is already voided.");

        batch.Status = BankPaymentBatchStatus.Voided;
        batch.VoidReason = command.Request.Reason.Trim();
        await bankRepo.UpdateBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);
        return BankPaymentDtoMapper.ToDto(batch, enc, true);
    }
}
