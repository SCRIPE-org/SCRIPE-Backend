using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Expenses;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Aggregates expense overview KPIs and multi-dimensional reports reconciled with accounting postings.</summary>
public sealed class GetExpenseReportsQueryHandler
    : IRequestHandler<GetExpenseReportsQuery, Result<ExpenseReportsResponse>>
{
    private readonly IExpenseRepository _expenses;
    private readonly IExpenseCategoryRepository _categories;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILegalEntityReader _legalEntities;
    private readonly IBranchReader? _branches;
    private readonly IDepartmentReader? _departments;

    public GetExpenseReportsQueryHandler(
        IExpenseRepository expenses,
        IExpenseCategoryRepository categories,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        FinanceOperationalScopeGuard scope,
        ILegalEntityReader legalEntities,
        IBranchReader? branches = null,
        IDepartmentReader? departments = null
    )
    {
        _expenses = expenses;
        _categories = categories;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _legalEntities = legalEntities;
        _branches = branches;
        _departments = departments;
    }

    public async Task<Result<ExpenseReportsResponse>> Handle(
        GetExpenseReportsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["finance.permissionDenied"]);

        var hasPerm =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("finance.expense-reports.view")
            || _currentUser.HasPermission("finance.expenses.view");
        if (!hasPerm)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.tenantRequired"]);

        var legalRes = FinanceHandlerSupport.ResolveOptionalId(request.LegalEntityId, _ids, _l);
        if (!legalRes.IsSuccess)
            return legalRes.Error;
        var catRes = FinanceHandlerSupport.ResolveOptionalId(request.CategoryId, _ids, _l);
        if (!catRes.IsSuccess)
            return catRes.Error;
        var branchRes = FinanceHandlerSupport.ResolveOptionalId(request.BranchId, _ids, _l);
        if (!branchRes.IsSuccess)
            return branchRes.Error;
        var deptRes = FinanceHandlerSupport.ResolveOptionalId(request.DepartmentId, _ids, _l);
        if (!deptRes.IsSuccess)
            return deptRes.Error;

        if (legalRes.Value.HasValue)
        {
            var legalCheck = await _legalEntities.GetByIdAsync(tenantId.Value, legalRes.Value.Value, ct);
            if (!legalCheck.IsSuccess || !legalCheck.Value.IsActive)
                return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);
        }

        var candidates = await _expenses.GetDistinctScopeCandidatesAsync(tenantId.Value, ct);
        var scopeFilter = await _scope.ResolveAccessibleScopeAsync(
            tenantId.Value,
            candidates,
            branchRes.Value,
            filterSiteId: null,
            deptRes.Value,
            ct: ct
        );
        if (!scopeFilter.IsSuccess)
            return scopeFilter.Error;

        IReadOnlyCollection<Guid>? allowedBranches = scopeFilter.Value.IsTenantWide
            ? null
            : scopeFilter.Value.AllowedBranchIds.ToArray();

        var rows = await _expenses.GetReportRowsAsync(
            tenantId.Value,
            legalRes.Value,
            catRes.Value,
            branchRes.Value,
            deptRes.Value,
            request.DateFrom,
            request.DateTo,
            allowedBranches,
            ct
        );

        var activeRows = rows
            .Where(r => r.Status != ExpenseStatus.Cancelled && r.Status != ExpenseStatus.Rejected)
            .ToList();

        var currency = activeRows.FirstOrDefault()?.CurrencyCode ?? "EGP";
        var approvedRows = activeRows.Where(r => r.Status == ExpenseStatus.Approved).ToList();
        var pendingRows = activeRows.Where(r => r.Status == ExpenseStatus.Submitted).ToList();
        var postedRows = activeRows.Where(r => r.Status == ExpenseStatus.Posted && r.JournalEntryId.HasValue).ToList();
        var paidRows = postedRows.Where(r => r.PaymentStatus == ExpensePaymentStatus.Paid).ToList();
        var outstandingRows = postedRows.Where(r => r.PaymentStatus == ExpensePaymentStatus.Outstanding).ToList();

        var catMap = (await _categories.GetByIdsAsync(tenantId.Value, activeRows.Select(r => r.CategoryId).Distinct().ToArray(), ct))
            .ToDictionary(x => x.Id);

        var branchNames = new Dictionary<Guid, string>();
        if (_branches is not null)
        {
            foreach (var bid in activeRows.Where(r => r.BranchId.HasValue).Select(r => r.BranchId!.Value).Distinct())
            {
                var br = await _branches.GetByIdAsync(tenantId.Value, bid, ct);
                if (br.IsSuccess)
                    branchNames[bid] = br.Value.Name;
            }
        }

        var deptNames = new Dictionary<Guid, (string En, string Ar)>();
        if (_departments is not null)
        {
            var deptIds = activeRows.Where(r => r.DepartmentId.HasValue).Select(r => r.DepartmentId!.Value).Distinct().ToArray();
            if (deptIds.Length > 0)
            {
                var depts = await _departments.GetByIdsAsync(tenantId.Value, deptIds, ct);
                foreach (var kv in depts)
                    deptNames[kv.Key] = (kv.Value.NameEn ?? kv.Value.Name, kv.Value.NameAr ?? kv.Value.Name);
            }
        }

        var legalNames = new Dictionary<Guid, string>();
        foreach (var lid in activeRows.Select(r => r.LegalEntityId).Distinct())
        {
            var le = await _legalEntities.GetByIdAsync(tenantId.Value, lid, ct);
            if (le.IsSuccess)
                legalNames[lid] = le.Value.Name;
        }

        var byCategory = BuildBuckets(
            activeRows,
            r => _ids.Encrypt(r.CategoryId),
            r => catMap.TryGetValue(r.CategoryId, out var c) ? c.NameEn : "-",
            r => catMap.TryGetValue(r.CategoryId, out var c) ? c.NameAr : "-"
        );
        var byBranch = BuildBuckets(
            activeRows,
            r => r.BranchId.HasValue ? _ids.Encrypt(r.BranchId.Value) : "unassigned",
            r => r.BranchId.HasValue && branchNames.TryGetValue(r.BranchId.Value, out var n) ? n : "Unassigned",
            r => r.BranchId.HasValue && branchNames.TryGetValue(r.BranchId.Value, out var n) ? n : "غير محدد"
        );
        var byDepartment = BuildBuckets(
            activeRows,
            r => r.DepartmentId.HasValue ? _ids.Encrypt(r.DepartmentId.Value) : "unassigned",
            r => r.DepartmentId.HasValue && deptNames.TryGetValue(r.DepartmentId.Value, out var n) ? n.En : "Unassigned",
            r => r.DepartmentId.HasValue && deptNames.TryGetValue(r.DepartmentId.Value, out var n) ? n.Ar : "غير محدد"
        );
        var byLegal = BuildBuckets(
            activeRows,
            r => _ids.Encrypt(r.LegalEntityId),
            r => legalNames.TryGetValue(r.LegalEntityId, out var n) ? n : "-",
            r => legalNames.TryGetValue(r.LegalEntityId, out var n) ? n : "-"
        );

        var monthly = activeRows
            .GroupBy(r => $"{r.ExpenseDate.Year:D4}-{r.ExpenseDate.Month:D2}")
            .OrderByDescending(g => g.Key)
            .Select(g => new ExpenseMonthlyTrendDto(
                g.Key,
                g.Count(),
                g.Sum(x => x.TotalAmount),
                g.Where(x => x.Status == ExpenseStatus.Posted && x.PaymentStatus == ExpensePaymentStatus.Paid).Sum(x => x.TotalAmount),
                g.Where(x => x.Status == ExpenseStatus.Posted && x.PaymentStatus == ExpensePaymentStatus.Outstanding).Sum(x => x.TotalAmount)
            ))
            .ToList();

        return Result<ExpenseReportsResponse>.Success(
            new ExpenseReportsResponse(
                currency,
                activeRows.Count,
                approvedRows.Count,
                pendingRows.Count,
                postedRows.Count,
                paidRows.Count,
                outstandingRows.Count,
                activeRows.Sum(x => x.TotalAmount),
                approvedRows.Sum(x => x.TotalAmount),
                pendingRows.Sum(x => x.TotalAmount),
                postedRows.Sum(x => x.TotalAmount),
                paidRows.Sum(x => x.TotalAmount),
                outstandingRows.Sum(x => x.TotalAmount),
                byCategory,
                byBranch,
                byDepartment,
                byLegal,
                monthly
            )
        );
    }

    private static List<ExpenseReportBucketDto> BuildBuckets(
        IReadOnlyList<ExpenseReportRowReadModel> rows,
        Func<ExpenseReportRowReadModel, string> keySelector,
        Func<ExpenseReportRowReadModel, string> labelEnSelector,
        Func<ExpenseReportRowReadModel, string> labelArSelector
    ) =>
        rows.GroupBy(keySelector)
            .Select(g =>
            {
                var first = g.First();
                return new ExpenseReportBucketDto(
                    g.Key,
                    labelEnSelector(first),
                    labelArSelector(first),
                    g.Count(),
                    g.Sum(x => x.TotalAmount),
                    g.Where(x => x.Status == ExpenseStatus.Posted && x.JournalEntryId.HasValue).Sum(x => x.TotalAmount),
                    g.Where(x => x.Status == ExpenseStatus.Posted && x.PaymentStatus == ExpensePaymentStatus.Paid).Sum(x => x.TotalAmount),
                    g.Where(x => x.Status == ExpenseStatus.Posted && x.PaymentStatus == ExpensePaymentStatus.Outstanding).Sum(x => x.TotalAmount)
                );
            })
            .OrderByDescending(x => x.TotalAmount)
            .ToList();
}
