using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Accounting;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Handles approving and atomically posting balanced journal entries.</summary>
public sealed class ApproveAndPostJournalEntryCommandHandlers
    : IRequestHandler<ApproveJournalEntryCommand, Result>,
        IRequestHandler<PostJournalEntryCommand, Result>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public ApproveAndPostJournalEntryCommandHandlers(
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

    public async Task<Result> Handle(ApproveJournalEntryCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.approve",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _journals.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.journalEntry"]]);

        if (entity.Status != JournalEntryStatus.Draft)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalCannotApprove"]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && entity.Version != request.RowVersion.Value)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);

        var check = await JournalEntryCommandSupport.ValidateEntryForPostingAsync(
            _periods,
            _accounts,
            _journals,
            _l,
            tenant.Value,
            entity,
            ct
        );
        if (!check.IsSuccess)
            return check.Error;

        entity.Status = JournalEntryStatus.Approved;
        entity.ApprovedAt = DateTime.UtcNow;
        entity.ApprovedBy = _currentUser.Id;
        entity.Version++;
        _journals.Update(entity);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);
        }

        return Result.Success();
    }

    public async Task<Result> Handle(PostJournalEntryCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.post",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var id = _ids.TryDecrypt(request.Id ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _journals.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.journalEntry"]]);

        if (!entity.CanPost)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalCannotPost"]);

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && entity.Version != request.RowVersion.Value)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);

        var check = await JournalEntryCommandSupport.ValidateEntryForPostingAsync(
            _periods,
            _accounts,
            _journals,
            _l,
            tenant.Value,
            entity,
            ct
        );
        if (!check.IsSuccess)
            return check.Error;

        var utcNow = DateTime.UtcNow;
        entity.Status = JournalEntryStatus.Posted;
        entity.ApprovedAt ??= utcNow;
        entity.ApprovedBy ??= _currentUser.Id;
        entity.PostedAt = utcNow;
        entity.PostedBy = _currentUser.Id;
        entity.TotalDebit = check.Value.Lines.Sum(l => l.DebitAmount);
        entity.TotalCredit = check.Value.Lines.Sum(l => l.CreditAmount);
        entity.Version++;
        _journals.Update(entity);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);
        }

        return Result.Success();
    }
}
