using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

/// <summary>Updates a draft journal entry header and lines with optimistic concurrency.</summary>
public sealed class UpdateJournalEntryCommandHandler
    : IRequestHandler<UpdateJournalEntryCommand, Result>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public UpdateJournalEntryCommandHandler(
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

    public async Task<Result> Handle(UpdateJournalEntryCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.update",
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

        if (!entity.CanEdit)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalNotDraft"]);

        if (request.RowVersion > 0 && entity.Version != request.RowVersion)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);

        var validated = await JournalEntryCommandSupport.ValidateAndBuildLinesAsync(
            _periods,
            _accounts,
            _ids,
            _l,
            tenant.Value,
            entity.LegalEntityId,
            request.AccountingPeriodId,
            request.EntryNumber,
            request.EntryDate,
            request.Description,
            request.CurrencyCode,
            request.Reference,
            request.Lines,
            entity.Id,
            ct
        );
        if (!validated.IsSuccess)
            return validated.Error;

        var number = request.EntryNumber.Trim().ToUpperInvariant();
        if (await _journals.ExistsByNumberAsync(tenant.Value, entity.LegalEntityId, number, entity.Id, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalNumberConflict"]);

        entity.AccountingPeriodId = validated.Value.PeriodId;
        entity.EntryNumber = number;
        entity.EntryDate = request.EntryDate;
        entity.Description = request.Description.Trim();
        entity.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        entity.Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
        entity.TotalDebit = validated.Value.TotalDebit;
        entity.TotalCredit = validated.Value.TotalCredit;
        entity.Version++;

        _journals.Update(entity);
        await _journals.ReplaceLinesAsync(tenant.Value, entity.Id, validated.Value.Lines, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);
        }
        catch (DbUpdateException ex)
            when (_unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.JournalEntryNumber))
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalNumberConflict"]);
        }

        return Result.Success();
    }
}
