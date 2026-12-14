using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Returns paginated, permission- and org-scope-filtered operating expenses.</summary>
public sealed class GetExpensesQueryHandler
    : IRequestHandler<GetExpensesQuery, Result<PagedResult<ExpenseListResponse>>>
{
    private readonly IExpenseRepository _expenses;
    private readonly IExpenseCategoryRepository _categories;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;
    private readonly FinanceOperationalScopeGuard _scope;

    public GetExpensesQueryHandler(
        IExpenseRepository expenses,
        IExpenseCategoryRepository categories,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities,
        FinanceOperationalScopeGuard scope
    )
    {
        _expenses = expenses;
        _categories = categories;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
        _scope = scope;
    }

    public async Task<Result<PagedResult<ExpenseListResponse>>> Handle(
        GetExpensesQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, "finance.expenses.view", _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountLegalIdInvalid"]);

        var legal = await _legalEntities.GetByIdAsync(tenant.Value, legalId.Value, ct);
        if (!legal.IsSuccess || !legal.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        var categoryRes = FinanceHandlerSupport.ResolveOptionalId(request.CategoryId, _ids, _l);
        if (!categoryRes.IsSuccess)
            return categoryRes.Error;
        var branchRes = FinanceHandlerSupport.ResolveOptionalId(request.BranchId, _ids, _l);
        if (!branchRes.IsSuccess)
            return branchRes.Error;
        var deptRes = FinanceHandlerSupport.ResolveOptionalId(request.DepartmentId, _ids, _l);
        if (!deptRes.IsSuccess)
            return deptRes.Error;

        var candidates = await _expenses.GetDistinctScopeCandidatesAsync(tenant.Value, ct);
        var scopeFilter = await _scope.ResolveAccessibleScopeAsync(
            tenant.Value,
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

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var (items, total) = await _expenses.GetPagedAsync(
            tenant.Value,
            legalId.Value,
            page,
            pageSize,
            request.Search,
            request.Status,
            request.PaymentStatus,
            categoryRes.Value,
            branchRes.Value,
            deptRes.Value,
            request.DateFrom,
            request.DateTo,
            request.SortBy,
            request.SortDirection,
            allowedBranches,
            ct
        );

        var catIds = items.Select(x => x.CategoryId).Distinct().ToArray();
        var catMap = (await _categories.GetByIdsAsync(tenant.Value, catIds, ct)).ToDictionary(x => x.Id);

        var mapped = new List<ExpenseListResponse>(items.Count);
        var encryptedLegal = _ids.Encrypt(legalId.Value);
        foreach (var e in items)
        {
            catMap.TryGetValue(e.CategoryId, out var cat);
            var attachments = await _expenses.GetAttachmentsAsync(tenant.Value, e.Id, ct);
            mapped.Add(
                new ExpenseListResponse(
                    _ids.Encrypt(e.Id),
                    encryptedLegal,
                    e.ExpenseNumber,
                    e.ExpenseDate,
                    e.Description,
                    _ids.Encrypt(e.CategoryId),
                    cat?.Code ?? string.Empty,
                    cat?.NameEn ?? string.Empty,
                    cat?.NameAr ?? string.Empty,
                    e.PayeeName,
                    e.ReferenceNumber,
                    e.CurrencyCode,
                    e.SubtotalAmount,
                    e.TaxAmount,
                    e.TotalAmount,
                    e.Status,
                    e.PaymentMode,
                    e.PaymentStatus,
                    e.BranchId.HasValue ? _ids.Encrypt(e.BranchId.Value) : null,
                    e.DepartmentId.HasValue ? _ids.Encrypt(e.DepartmentId.Value) : null,
                    e.JournalEntryId.HasValue ? _ids.Encrypt(e.JournalEntryId.Value) : null,
                    e.JournalEntryNumber,
                    attachments.Count,
                    e.CreatedAt,
                    e.Version
                )
            );
        }

        return Result<PagedResult<ExpenseListResponse>>.Success(
            new PagedResult<ExpenseListResponse>(mapped, total, page, pageSize)
        );
    }
}
