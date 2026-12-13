using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Commands;

internal static class AccountingPeriodCommandSupport
{
    public static bool AreFieldsValid(
        string? code,
        string? nameEn,
        string? nameAr,
        int fiscalYear,
        int periodNumber,
        DateOnly startDate,
        DateOnly endDate
    ) =>
        !string.IsNullOrWhiteSpace(code)
        && code.Trim().Length <= 32
        && !string.IsNullOrWhiteSpace(nameEn)
        && nameEn.Trim().Length <= 200
        && !string.IsNullOrWhiteSpace(nameAr)
        && nameAr.Trim().Length <= 200
        && fiscalYear >= 1900
        && fiscalYear <= 2999
        && periodNumber >= 1
        && periodNumber <= 24
        && endDate >= startDate;

    public static async Task<Result> ValidateUniquenessAndOverlapAsync(
        IAccountingPeriodRepository repository,
        ILocalizer l,
        Guid tenantId,
        Guid legalEntityId,
        string code,
        int fiscalYear,
        int periodNumber,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeId,
        CancellationToken ct
    )
    {
        if (await repository.ExistsByCodeAsync(tenantId, legalEntityId, code, excludeId, ct))
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.periodCodeConflict"]);

        if (
            await repository.ExistsByFiscalYearAndNumberAsync(
                tenantId,
                legalEntityId,
                fiscalYear,
                periodNumber,
                excludeId,
                ct
            )
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                l["finance.periodFiscalNumberConflict"]
            );

        if (
            await repository.HasOverlappingDatesAsync(
                tenantId,
                legalEntityId,
                startDate,
                endDate,
                excludeId,
                ct
            )
        )
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.periodDateOverlap"]);

        return Result.Success();
    }

    public static Result MapSaveConflict(
        IFinanceUnitOfWork unitOfWork,
        ILocalizer l,
        DbUpdateException ex
    )
    {
        unitOfWork.DiscardTrackedChangesAfterFailedSave();
        if (unitOfWork.IsUniqueConstraintViolation(ex, FinanceUniqueConstraint.AccountingPeriodCode))
            return Error.Conflict(ErrorCodes.OperationConflict, l["finance.periodCodeConflict"]);

        if (
            unitOfWork.IsUniqueConstraintViolation(
                ex,
                FinanceUniqueConstraint.AccountingPeriodFiscalNumber
            )
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                l["finance.periodFiscalNumberConflict"]
            );

        return Error.Conflict(ErrorCodes.OperationConflict, l["finance.periodChanged"]);
    }
}
