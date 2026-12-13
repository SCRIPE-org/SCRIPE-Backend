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

/// <summary>Handles creating a new accounting period.</summary>
public sealed class CreateAccountingPeriodCommandHandler
    : IRequestHandler<CreateAccountingPeriodCommand, Result<string>>
{
    private readonly IAccountingPeriodRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public CreateAccountingPeriodCommandHandler(
        IAccountingPeriodRepository repository,
        IIdEncryptionService idEncryption,
        IFinanceUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        FinanceOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _scope = scope;
    }

    public async Task<Result<string>> Handle(
        CreateAccountingPeriodCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.periods.create",
            _l
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var legalId = _idEncryption.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (
            !legalId.HasValue
            || legalId == Guid.Empty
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

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legalEntity.IsSuccess || !legalEntity.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.periodLegalEntityInvalid"]);

        var code = request.Code.Trim().ToUpperInvariant();
        var conflictCheck = await AccountingPeriodCommandSupport.ValidateUniquenessAndOverlapAsync(
            _repository,
            _l,
            tenant.Value,
            legalId.Value,
            code,
            request.FiscalYear,
            request.PeriodNumber,
            request.StartDate,
            request.EndDate,
            null,
            ct
        );
        if (!conflictCheck.IsSuccess)
            return conflictCheck.Error;

        var period = new AccountingPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            LegalEntityId = legalId.Value,
            Code = code,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            FiscalYear = request.FiscalYear,
            PeriodNumber = request.PeriodNumber,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = AccountingPeriodStatus.Open,
        };

        await _repository.AddAsync(period, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            return AccountingPeriodCommandSupport.MapSaveConflict(_unitOfWork, _l, ex).Error;
        }

        return _idEncryption.Encrypt(period.Id);
    }
}
