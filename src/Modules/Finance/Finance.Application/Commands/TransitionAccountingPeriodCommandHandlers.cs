using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Handles lifecycle state transitions (Close, Reopen, Lock) for accounting periods.</summary>
public sealed class TransitionAccountingPeriodCommandHandler
    : IRequestHandler<CloseAccountingPeriodCommand, Result>,
        IRequestHandler<ReopenAccountingPeriodCommand, Result>,
        IRequestHandler<LockAccountingPeriodCommand, Result>
{
    private readonly IAccountingPeriodRepository _repository;
    private readonly IJournalEntryRepository _journals;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public TransitionAccountingPeriodCommandHandler(
        IAccountingPeriodRepository repository,
        IJournalEntryRepository journals,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _journals = journals;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public Task<Result> Handle(CloseAccountingPeriodCommand request, CancellationToken ct) =>
        TransitionAsync(
            request.Id,
            request.RowVersion,
            "finance.periods.close",
            requireNoUnpostedJournals: true,
            period => period.TryClose(_currentUser.Id, DateTime.UtcNow),
            ct
        );

    public Task<Result> Handle(ReopenAccountingPeriodCommand request, CancellationToken ct) =>
        TransitionAsync(
            request.Id,
            request.RowVersion,
            "finance.periods.reopen",
            requireNoUnpostedJournals: false,
            period => period.TryReopen(),
            ct
        );

    public Task<Result> Handle(LockAccountingPeriodCommand request, CancellationToken ct) =>
        TransitionAsync(
            request.Id,
            request.RowVersion,
            "finance.periods.lock",
            requireNoUnpostedJournals: true,
            period => period.TryLock(_currentUser.Id, DateTime.UtcNow),
            ct
        );

    private async Task<Result> TransitionAsync(
        string rawId,
        long? expectedVersion,
        string permission,
        bool requireNoUnpostedJournals,
        Func<AccountingPeriod, bool> applyTransition,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var id = _idEncryption.TryDecrypt(rawId ?? string.Empty);
        if (!id.HasValue || id == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.invalidId"]);

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.accountingPeriod"]]);

        if (expectedVersion.HasValue && expectedVersion.Value > 0 && entity.Version != expectedVersion.Value)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodChanged"]);

        if (
            requireNoUnpostedJournals
            && await _journals.HasUnpostedEntriesForPeriodAsync(tenant.Value, entity.Id, ct)
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodHasUnpostedJournals"]);
        }

        if (!applyTransition(entity))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodInvalidTransition"]);

        entity.Version++;
        _repository.Update(entity);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodChanged"]);
        }

        return Result.Success();
    }
}
