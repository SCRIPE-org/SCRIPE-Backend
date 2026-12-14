using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class ExpensesControllerTests
{
    [Fact]
    public async Task DeclaresFinanceModuleAndGranularPermissions()
    {
        foreach (var type in new[] { typeof(ExpenseCategoriesController), typeof(ExpensesController), typeof(ExpenseReportsController) })
        {
            var mod = (BelongsToModuleAttribute?)Attribute.GetCustomAttribute(type, typeof(BelongsToModuleAttribute));
            Assert.Equal("Finance", mod?.ModuleName);
        }

        AssertPermission(typeof(ExpenseCategoriesController), nameof(ExpenseCategoriesController.GetAll), "finance.expenses.view");
        AssertPermission(typeof(ExpenseCategoriesController), nameof(ExpenseCategoriesController.Create), "finance.expense-categories.manage");
        AssertPermission(typeof(ExpenseCategoriesController), nameof(ExpenseCategoriesController.Update), "finance.expense-categories.manage");
        AssertPermission(typeof(ExpenseCategoriesController), nameof(ExpenseCategoriesController.ToggleStatus), "finance.expense-categories.manage");

        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.GetAll), "finance.expenses.view");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.GetById), "finance.expenses.view");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Create), "finance.expenses.create");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Update), "finance.expenses.update");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Submit), "finance.expenses.submit");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Approve), "finance.expenses.approve");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Reject), "finance.expenses.reject");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Post), "finance.expenses.post");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.Cancel), "finance.expenses.cancel");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.UploadAttachment), "finance.expenses.update");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.DownloadAttachment), "finance.expenses.view");
        AssertPermission(typeof(ExpensesController), nameof(ExpensesController.DeleteAttachment), "finance.expenses.update");

        AssertPermission(typeof(ExpenseReportsController), nameof(ExpenseReportsController.GetReports), "finance.expense-reports.view");

        var controller = new ExpensesController(Substitute.For<ISender>());
        var emptyUpload = await controller.UploadAttachment("exp-1", null);
        var obj = Assert.IsType<ObjectResult>(emptyUpload);
        Assert.Equal(422, obj.StatusCode);
    }

    private static void AssertPermission(Type type, string methodName, string expectedPermission)
    {
        var attr = (PermissionRequiredAttribute?)Attribute.GetCustomAttribute(
            type.GetMethod(methodName)!,
            typeof(PermissionRequiredAttribute)
        );
        Assert.Equal(expectedPermission, attr?.Permission);
    }
}
