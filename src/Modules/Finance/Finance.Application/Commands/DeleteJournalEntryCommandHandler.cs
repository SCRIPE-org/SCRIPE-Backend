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

/// <summary>Soft-deletes a draft journal entry while strictly preserving posted or reversed entries.</summary>
public sealed class DeleteJournalEntryCommandHandler
    : IRequestHandler<DeleteJournalEntryCommand, Result>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IIdEncryptionService _ids;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public DeleteJournalEntryCommandHandler(
        IJournalEntryRepository journals,
        IIdEncryptionService ids,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _journals = journals;
        _ids = ids;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result> Handle(DeleteJournalEntryCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.journals.delete",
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

        if (request.RowVersion.HasValue && request.RowVersion.Value > 0 && entity.Version != request.RowVersion.Value)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.journalChanged"]);

        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;
        entity.Version++;
        _journals.Update(entity);
        await _journals.MarkLinesDeletedAsync(tenant.Value, entity.Id, ct);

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
