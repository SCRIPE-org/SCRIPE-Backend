using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Creates an opposite posted reversing entry and marks the original entry reversed atomically.</summary>
public sealed class ReverseJournalEntryCommandHandler
    : IRequestHandler<ReverseJournalEntryCommand, Result<string>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public ReverseJournalEntryCommandHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _journals = journals;
        _periods = periods;
        _accounts = accounts;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result<string>> Handle(
        ReverseJournalEntryCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.reverse",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
            return Error.Validation(ErrorCodes.Required, _l["finance.journalReversalReasonRequired"]);

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var original = await _journals.GetByIdAsync(id.Value, ct);
        if (original is null || original.TenantId != tenant.Value || original.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.journalEntry"]]);

        if (original.Status != JournalEntryStatus.Posted || original.ReversedByEntryId.HasValue)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalCannotReverse"]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && original.Version != request.RowVersion.Value)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);

        Guid targetPeriodId = original.AccountingPeriodId;
        if (!string.IsNullOrWhiteSpace(request.ReversalPeriodId))
        {
            var decryptedPeriod = _ids.TryDecrypt(request.ReversalPeriodId);
            if (!decryptedPeriod.HasValue || decryptedPeriod == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalPeriodInvalid"]);
            targetPeriodId = decryptedPeriod.Value;
        }

        var targetPeriod = await _periods.GetByIdAsync(targetPeriodId, ct);
        if (
            targetPeriod is null
            || targetPeriod.TenantId != tenant.Value
            || targetPeriod.LegalEntityId != original.LegalEntityId
            || !targetPeriod.IsOpenForPosting
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalPeriodInvalid"]);
        }

        var reversalDate = request.ReversalDate ?? original.EntryDate;
        if (reversalDate < targetPeriod.StartDate || reversalDate > targetPeriod.EndDate)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalDateOutsidePeriod"]);

        var originalLines = await _journals.GetLinesAsync(tenant.Value, original.Id, ct);
        if (originalLines.Count < 2)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.journalUnbalanced"]);

        var accountIds = originalLines.Select(l => l.AccountingAccountId).Distinct().ToArray();
        var accountMap = (await _accounts.GetByIdsAsync(tenant.Value, accountIds, ct)).ToDictionary(x => x.Id);
        foreach (var line in originalLines)
        {
            if (
                !accountMap.TryGetValue(line.AccountingAccountId, out var acc)
                || acc.LegalEntityId != original.LegalEntityId
                || acc.IsDeleted
                || !acc.IsActive
                || !acc.IsPostable
            )
            {
                return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalAccountInvalid"]);
            }
        }

        var reversalNumberBase = original.EntryNumber.Length > 40
            ? $"{original.EntryNumber[..40]}-REV"
            : $"{original.EntryNumber}-REV";
        var reversalNumber = reversalNumberBase;
        if (await _journals.ExistsByNumberAsync(tenant.Value, original.LegalEntityId, reversalNumber, null, ct))
            reversalNumber = $"{reversalNumberBase[..Math.Min(reversalNumberBase.Length, 41)]}-{Guid.NewGuid():N}"[..48];

        var utcNow = DateTime.UtcNow;
        var reason = request.Reason.Trim();
        var reversalId = Guid.NewGuid();
        var reversal = new JournalEntry
        {
            Id = reversalId,
            TenantId = tenant.Value,
            LegalEntityId = original.LegalEntityId,
            AccountingPeriodId = targetPeriod.Id,
            EntryNumber = reversalNumber,
            EntryDate = reversalDate,
            Description = $"Reversal of {original.EntryNumber}: {reason}"[..Math.Min(500, $"Reversal of {original.EntryNumber}: {reason}".Length)],
            CurrencyCode = original.CurrencyCode,
            Reference = original.Reference,
            Status = JournalEntryStatus.Posted,
            TotalDebit = original.TotalCredit,
            TotalCredit = original.TotalDebit,
            ApprovedAt = utcNow,
            ApprovedBy = _currentUser.Id,
            PostedAt = utcNow,
            PostedBy = _currentUser.Id,
            ReversalOfEntryId = original.Id,
            ReversalReason = reason,
        };

        var reversalLines = originalLines
            .Select(line => new JournalEntryLine
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Value,
                JournalEntryId = reversalId,
                LegalEntityId = original.LegalEntityId,
                AccountingAccountId = line.AccountingAccountId,
                BranchId = line.BranchId,
                DepartmentId = line.DepartmentId,
                LineNumber = line.LineNumber,
                Description = line.Description,
                DebitAmount = line.CreditAmount,
                CreditAmount = line.DebitAmount,
            })
            .ToList();

        original.Status = JournalEntryStatus.Reversed;
        original.ReversedByEntryId = reversalId;
        original.ReversalReason = reason;
        original.Version++;

        await _journals.AddAsync(reversal, ct);
        await _journals.AddLinesAsync(reversalLines, ct);
        _journals.Update(original);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);
        }

        return _ids.Encrypt(reversalId);
    }
}
