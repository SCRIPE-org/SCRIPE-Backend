using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Computes a reconciled Trial Balance directly from posted journal entry movements.</summary>
public sealed class GetTrialBalanceQueryHandler
    : IRequestHandler<GetTrialBalanceQuery, Result<TrialBalanceResponse>>
{
    private readonly IJournalEntryRepository _journals;
    private readonly IAccountingPeriodRepository _periods;
    private readonly IAccountingAccountRepository _accounts;
    private readonly ILegalEntityReader _legalEntities;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _idMapper;

    public GetTrialBalanceQueryHandler(
        IJournalEntryRepository journals,
        IAccountingPeriodRepository periods,
        IAccountingAccountRepository accounts,
        ILegalEntityReader legalEntities,
        ICurrentUser currentUser,
        ILocalizer localizer,
        FinanceOperationalScopeGuard scope,
        IIdEncryptionService ids,
        SecureIdMapper idMapper
    )
    {
        _journals = journals;
        _periods = periods;
        _accounts = accounts;
        _legalEntities = legalEntities;
        _currentUser = currentUser;
        _localizer = localizer;
        _scope = scope;
        _ids = ids;
        _idMapper = idMapper;
    }

    public async Task<Result<TrialBalanceResponse>> Handle(
        GetTrialBalanceQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(
            _currentUser,
            "finance.trial-balance.view",
            _localizer
        );
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!await _scope.HasTenantWideScopeAsync(tenant.Value, ct))
            return Error.Forbidden(ErrorCodes.Forbidden, _localizer["finance.permissionDenied"]);

        var legalEntityId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalEntityId.HasValue || legalEntityId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        var legalEntity = await _legalEntities.GetByIdAsync(tenant.Value, legalEntityId.Value, ct);
        if (!legalEntity.IsSuccess || legalEntity.Value.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _localizer["finance.recordNotFound"]);

        if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value > request.ToDate.Value)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidDateRange"]);

        var dateWindow = await ResolveDateWindowAsync(tenant.Value, legalEntityId.Value, request, ct);
        if (!dateWindow.IsSuccess)
            return dateWindow.Error;

        var (effectiveFrom, effectiveTo) = dateWindow.Value;
        var branchId = DecryptOptionalGuid(request.BranchId, out var branchValid);
        var departmentId = DecryptOptionalGuid(request.DepartmentId, out var deptValid);
        if (!branchValid || !deptValid)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidId"]);

        var accounts = await _accounts.GetAllForLegalEntityAsync(tenant.Value, legalEntityId.Value, ct);
        var openingList = effectiveFrom.HasValue
            ? await _journals.GetPostedAccountBalancesBeforeDateAsync(
                tenant.Value,
                legalEntityId.Value,
                effectiveFrom.Value,
                null,
                branchId,
                departmentId,
                ct
            )
            : [];
        var periodList = await _journals.GetPostedPeriodAccountTotalsAsync(
            tenant.Value,
            legalEntityId.Value,
            effectiveFrom,
            effectiveTo,
            branchId,
            departmentId,
            ct
        );

        var (rows, totalOpenDr, totalOpenCr, totalPeriodDr, totalPeriodCr, totalCloseDr, totalCloseCr) =
            TrialBalanceCalculator.BuildRows(
                accounts,
                openingList,
                periodList,
                request.IncludeHierarchy,
                request.IncludeZeroBalances,
                _idMapper
            );

        var isBalanced =
            totalOpenDr == totalOpenCr
            && totalPeriodDr == totalPeriodCr
            && totalCloseDr == totalCloseCr;

        return new TrialBalanceResponse(
            _idMapper.Encrypt(legalEntityId.Value),
            request.FiscalYear,
            string.IsNullOrWhiteSpace(request.AccountingPeriodId) ? null : request.AccountingPeriodId,
            effectiveFrom,
            effectiveTo,
            "EGP",
            request.IncludeZeroBalances,
            request.IncludeHierarchy,
            totalOpenDr,
            totalOpenCr,
            totalPeriodDr,
            totalPeriodCr,
            totalCloseDr,
            totalCloseCr,
            isBalanced,
            rows
        );
    }

    private async Task<Result<(DateOnly? From, DateOnly? To)>> ResolveDateWindowAsync(
        Guid tenantId,
        Guid legalEntityId,
        GetTrialBalanceQuery request,
        CancellationToken ct
    )
    {
        DateOnly? from = request.FromDate;
        DateOnly? to = request.ToDate;

        if (!string.IsNullOrWhiteSpace(request.AccountingPeriodId))
        {
            var periodId = _ids.TryDecrypt(request.AccountingPeriodId);
            if (!periodId.HasValue || periodId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.journalPeriodInvalid"]);

            var period = await _periods.GetByIdAsync(periodId.Value, ct);
            if (period is null || period.TenantId != tenantId || period.LegalEntityId != legalEntityId || period.IsDeleted)
                return Error.NotFound(ErrorCodes.NotFound, _localizer["entity.notFound", _localizer["entities.accountingPeriod"]]);

            from = from.HasValue && from.Value > period.StartDate ? from.Value : period.StartDate;
            to = to.HasValue && to.Value < period.EndDate ? to.Value : period.EndDate;
        }
        else if (request.FiscalYear.HasValue)
        {
            var (yrPeriods, _) = await _periods.GetPagedAsync(
                tenantId, legalEntityId, 1, 100, null, request.FiscalYear.Value, null, ct
            );
            var yrStart = yrPeriods.Count > 0 ? yrPeriods.Min(p => p.StartDate) : new DateOnly(request.FiscalYear.Value, 1, 1);
            var yrEnd = yrPeriods.Count > 0 ? yrPeriods.Max(p => p.EndDate) : new DateOnly(request.FiscalYear.Value, 12, 31);
            from = from.HasValue && from.Value > yrStart ? from.Value : yrStart;
            to = to.HasValue && to.Value < yrEnd ? to.Value : yrEnd;
        }

        if (from.HasValue && to.HasValue && from.Value > to.Value)
            return Error.Validation(ErrorCodes.InvalidFormat, _localizer["finance.invalidDateRange"]);

        return (from, to);
    }

    private Guid? DecryptOptionalGuid(string? raw, out bool valid)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            valid = true;
            return null;
        }
        var decoded = _ids.TryDecrypt(raw);
        valid = decoded.HasValue && decoded.Value != Guid.Empty;
        return decoded;
    }
}
