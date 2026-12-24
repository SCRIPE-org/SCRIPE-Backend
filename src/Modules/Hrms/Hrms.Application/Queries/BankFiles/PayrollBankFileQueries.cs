using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Commands.BankFiles;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.BankFiles;

public sealed record PreviewPayrollBankPaymentFileQuery(string PayrollRunId)
    : IQuery<Result<PayrollBankPaymentPreviewDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class PreviewPayrollBankPaymentFileQueryHandler(
    IPayrollBankPaymentRepository bankRepo,
    IPayrollRunRepository runRepo,
    IStaffPersonalRecordRepository personalRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<PreviewPayrollBankPaymentFileQuery, Result<PayrollBankPaymentPreviewDto>>
{
    public async Task<Result<PayrollBankPaymentPreviewDto>> Handle(
        PreviewPayrollBankPaymentFileQuery query,
        CancellationToken ct
    )
    {
        var runId = enc.TryDecrypt(query.PayrollRunId);
        if (!runId.HasValue) return Error.Validation("InvalidRunId", "Invalid payroll run ID.");
        var run = await runRepo.GetByIdAsync(runId.Value, ct);
        if (run is null || run.TenantId != currentUser.TenantId)
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        if (run.Status != PayrollRunStatus.Finalized)
            return Error.Conflict("RunNotFinalized", "Bank payment preview requires a finalized payroll run.");

        var employees = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("payroll-bank-files.export");
        var activeBatch = await bankRepo.GetActiveBatchByPayrollRunIdAsync(run.Id, ct);

        var items = new List<PayrollBankPaymentItemDto>(employees.Count);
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

            items.Add(new PayrollBankPaymentItemDto(
                enc.Encrypt(e.StaffMemberId),
                e.StaffMember?.EmployeeCode ?? string.Empty,
                e.StaffMember?.DisplayName ?? string.Empty,
                pr?.PaymentChannel ?? PayrollPaymentChannel.BankTransfer,
                pr?.BankName,
                pr?.BankBranchCode,
                PersonalRecordMaskingHelper.MaskIdentifier(pr?.BankAccountNumber),
                PersonalRecordMaskingHelper.MaskIdentifier(pr?.Iban),
                canView ? (pr?.BankAccountHolderName ?? e.StaffMember?.DisplayName) : null,
                canView ? e.NetPayable : null,
                "EGP",
                status,
                message
            ));
        }

        return new PayrollBankPaymentPreviewDto(
            enc.Encrypt(run.Id),
            run.RunNumber,
            run.PayrollPeriod?.Name ?? string.Empty,
            employees.Count,
            eligible,
            excluded,
            canView ? totalNet : null,
            "EGP",
            activeBatch is not null,
            BankPaymentFileConstants.GenericFormatDisclaimer,
            !canView,
            items
        );
    }
}

public sealed record GetPayrollBankPaymentBatchesQuery()
    : IQuery<Result<IReadOnlyList<PayrollBankPaymentBatchDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollBankPaymentBatchesQueryHandler(
    IPayrollBankPaymentRepository bankRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetPayrollBankPaymentBatchesQuery, Result<IReadOnlyList<PayrollBankPaymentBatchDto>>>
{
    public async Task<Result<IReadOnlyList<PayrollBankPaymentBatchDto>>> Handle(
        GetPayrollBankPaymentBatchesQuery query,
        CancellationToken ct
    )
    {
        var list = await bankRepo.ListBatchesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("payroll-bank-files.export");
        return list.Select(b => BankPaymentDtoMapper.ToDto(b, enc, canView)).ToList();
    }
}

public sealed record GetPayrollBankPaymentBatchByIdQuery(string Id)
    : IQuery<Result<PayrollBankPaymentBatchDetailDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollBankPaymentBatchByIdQueryHandler(
    IPayrollBankPaymentRepository bankRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetPayrollBankPaymentBatchByIdQuery, Result<PayrollBankPaymentBatchDetailDto>>
{
    public async Task<Result<PayrollBankPaymentBatchDetailDto>> Handle(
        GetPayrollBankPaymentBatchByIdQuery query,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(query.Id);
        if (!id.HasValue) return Error.Validation("InvalidBatchId", "Invalid batch ID.");
        var batch = await bankRepo.GetBatchByIdAsync(id.Value, ct);
        if (batch is null || batch.TenantId != currentUser.TenantId)
            return Error.NotFound("BatchNotFound", "Bank payment batch not found.");
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("payroll-bank-files.export");
        return BankPaymentDtoMapper.ToDetail(batch, enc, canView);
    }
}
