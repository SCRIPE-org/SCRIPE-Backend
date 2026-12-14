using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Finance.Application.DTOs;

namespace Finance.Application.Commands;

/// <summary>Creates a legal-entity scoped operating expense category mapped to an Expense account.</summary>
public sealed record CreateExpenseCategoryCommand(
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    string? Description,
    string? ParentCategoryId,
    string DefaultExpenseAccountId,
    bool IsActive = true
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["ExpenseCategories:", "Expenses:"];
}

/// <summary>Updates an operating expense category and its default account mapping.</summary>
public sealed record UpdateExpenseCategoryCommand(
    string Id,
    string Code,
    string NameEn,
    string NameAr,
    string? Description,
    string? ParentCategoryId,
    string DefaultExpenseAccountId,
    bool IsActive,
    long RowVersion = 0
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["ExpenseCategories:", "Expenses:"];
}

/// <summary>Updates only active state of an expense category.</summary>
public sealed record ToggleExpenseCategoryStatusCommand(
    string Id,
    bool IsActive,
    long? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["ExpenseCategories:", "Expenses:"];
}
