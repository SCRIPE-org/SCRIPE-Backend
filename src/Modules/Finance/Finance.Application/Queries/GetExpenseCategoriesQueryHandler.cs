using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Returns legal-entity scoped operating expense categories with account labels.</summary>
public sealed class GetExpenseCategoriesQueryHandler
    : IRequestHandler<GetExpenseCategoriesQuery, Result<PagedResult<ExpenseCategoryResponse>>>
{
    private readonly IExpenseCategoryRepository _categories;
    private readonly IAccountingAccountRepository _accounts;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILegalEntityReader _legalEntities;

    public GetExpenseCategoriesQueryHandler(
        IExpenseCategoryRepository categories,
        IAccountingAccountRepository accounts,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILegalEntityReader legalEntities
    )
    {
        _categories = categories;
        _accounts = accounts;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _legalEntities = legalEntities;
    }

    public async Task<Result<PagedResult<ExpenseCategoryResponse>>> Handle(
        GetExpenseCategoriesQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["finance.permissionDenied"]);

        var hasPerm =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("finance.expenses.view")
            || _currentUser.HasPermission("finance.expense-categories.manage");
        if (!hasPerm)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["finance.permissionDenied"]);

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.tenantRequired"]);

        var legalId = _ids.TryDecrypt(request.LegalEntityId ?? string.Empty);
        if (!legalId.HasValue || legalId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.accountLegalIdInvalid"]);

        var legal = await _legalEntities.GetByIdAsync(tenantId.Value, legalId.Value, ct);
        if (!legal.IsSuccess || !legal.Value.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.accountLegalEntityInvalid"]);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var (items, total) = await _categories.GetPagedAsync(
            tenantId.Value,
            legalId.Value,
            page,
            pageSize,
            request.Search,
            request.IsActive,
            ct
        );

        var accountIds = items.Select(x => x.DefaultExpenseAccountId).Distinct().ToArray();
        var accountMap = (await _accounts.GetByIdsAsync(tenantId.Value, accountIds, ct))
            .ToDictionary(x => x.Id);

        var parentIds = items
            .Where(x => x.ParentCategoryId.HasValue)
            .Select(x => x.ParentCategoryId!.Value)
            .Distinct()
            .ToArray();
        var parentMap = (await _categories.GetByIdsAsync(tenantId.Value, parentIds, ct))
            .ToDictionary(x => x.Id);

        var encryptedLegal = _ids.Encrypt(legalId.Value);
        var mapped = items
            .Select(c =>
            {
                accountMap.TryGetValue(c.DefaultExpenseAccountId, out var acc);
                var parent =
                    c.ParentCategoryId.HasValue && parentMap.TryGetValue(c.ParentCategoryId.Value, out var p)
                        ? p
                        : null;
                return new ExpenseCategoryResponse(
                    _ids.Encrypt(c.Id),
                    encryptedLegal,
                    c.Code,
                    c.NameEn,
                    c.NameAr,
                    c.Description,
                    c.ParentCategoryId.HasValue ? _ids.Encrypt(c.ParentCategoryId.Value) : null,
                    parent?.NameEn,
                    parent?.NameAr,
                    _ids.Encrypt(c.DefaultExpenseAccountId),
                    acc?.Code ?? string.Empty,
                    acc?.NameEn ?? string.Empty,
                    acc?.NameAr ?? string.Empty,
                    c.IsActive,
                    c.Version
                );
            })
            .ToList();

        return Result<PagedResult<ExpenseCategoryResponse>>.Success(
            new PagedResult<ExpenseCategoryResponse>(mapped, total, page, pageSize)
        );
    }
}
