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

/// <summary>Handles updating an open accounting period.</summary>
public sealed class UpdateAccountingPeriodCommandHandler
    : IRequestHandler<UpdateAccountingPeriodCommand, Result>
{
    private readonly IAccountingPeriodRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;

    public UpdateAccountingPeriodCommandHandler(
        IAccountingPeriodRepository repository,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
    }

    public async Task<Result> Handle(UpdateAccountingPeriodCommand request, CancellationToken ct)
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.periods.update",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var id = _idEncryption.TryDecrypt(request.Id ?? string.Empty);
        if (
            !id.HasValue
            || id == Guid.Empty
            || !AccountingPeriodCommandSupport.AreFieldsValid(
                request.Code,
                request.NameEn,
                request.NameAr,
                request.FiscalYear,
                request.PeriodNumber,
                request.StartDate,
                request.EndDate
            )
        )
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.periodInvalidFields"]);
        }

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null || entity.TenantId != tenant.Value || entity.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["entity.notFound", _l["entities.accountingPeriod"]]);

        if (entity.Status != AccountingPeriodStatus.Open)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodNotOpenForEdit"]);

        if (request.RowVersion > 0 && entity.Version != request.RowVersion)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.periodChanged"]);

        var code = request.Code.Trim().ToUpperInvariant();
        var conflictCheck = await AccountingPeriodCommandSupport.ValidateUniquenessAndOverlapAsync(
            _repository,
            _l,
            tenant.Value,
            entity.LegalEntityId,
            code,
            request.FiscalYear,
            request.PeriodNumber,
            request.StartDate,
            request.EndDate,
            entity.Id,
            ct
        );
        if (!conflictCheck.IsSuccess)
            return conflictCheck.Error;

        entity.Code = code;
        entity.NameEn = request.NameEn.Trim();
        entity.NameAr = request.NameAr.Trim();
        entity.FiscalYear = request.FiscalYear;
        entity.PeriodNumber = request.PeriodNumber;
        entity.StartDate = request.StartDate;
        entity.EndDate = request.EndDate;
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
        catch (DbUpdateException ex)
        {
            return AccountingPeriodCommandSupport.MapSaveConflict(_unitOfWork, _l, ex);
        }

        return Result.Success();
    }
}
