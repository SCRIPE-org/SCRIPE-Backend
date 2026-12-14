namespace Finance.Application.DTOs;

/// <summary>Expense category summary and detail item.</summary>
public sealed record ExpenseCategoryResponse(
    string Id,
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    string? Description,
    string? ParentCategoryId,
    string? ParentCategoryNameEn,
    string? ParentCategoryNameAr,
    string DefaultExpenseAccountId,
    string DefaultAccountCode,
    string DefaultAccountNameEn,
    string DefaultAccountNameAr,
    bool IsActive,
    long RowVersion
);

/// <summary>Request payload to create a legal-entity expense category.</summary>
public sealed record CreateExpenseCategoryRequest(
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    string? Description,
    string? ParentCategoryId,
    string DefaultExpenseAccountId,
    bool IsActive = true
);

/// <summary>Request payload to update an expense category.</summary>
public sealed record UpdateExpenseCategoryRequest(
    string Code,
    string NameEn,
    string NameAr,
    string? Description,
    string? ParentCategoryId,
    string DefaultExpenseAccountId,
    bool IsActive,
    long RowVersion = 0
);
