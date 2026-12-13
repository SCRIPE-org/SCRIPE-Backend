using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class AccountingAccountsControllerTests
{
    [Theory]
    [InlineData(nameof(AccountingAccountsController.GetAll), "finance.accounts.view")]
    [InlineData(nameof(AccountingAccountsController.GetById), "finance.accounts.view")]
    [InlineData(nameof(AccountingAccountsController.Create), "finance.accounts.create")]
    [InlineData(nameof(AccountingAccountsController.Update), "finance.accounts.update")]
    [InlineData(nameof(AccountingAccountsController.Delete), "finance.accounts.delete")]
    public void ActionsDeclareTheirSpecificPermission(string actionName, string permission)
    {
        var controller = typeof(AccountingAccountsController);
        Assert.Null(controller.GetCustomAttribute<NonControllerAttribute>());
        Assert.NotEmpty(controller.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(controller.GetCustomAttribute<AdminOnlyAttribute>());
        Assert.Equal("finance.accounts", controller.GetCustomAttribute<API.Filters.ResourceAttribute>()?.ResourceName);
        Assert.Contains(controller.GetMethod(actionName)!.GetCustomAttributes<PermissionRequiredAttribute>(),
            attribute => attribute.Permission == permission);
    }

    [Fact]
    public async Task ListReturnsForbiddenAndForwardsScopedFilters()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetAccountingAccountsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AccountingAccountListResponse>>>(Error.Forbidden(ErrorCodes.Forbidden, "Denied")));
        var controller = new AccountingAccountsController(sender);

        var response = await controller.GetAll("legal", 1, 500, "cash", 1, true, false, "parent", false);

        Assert.Equal(403, Assert.IsType<ObjectResult>(response).StatusCode);
        await sender.Received(1).Send(Arg.Is<GetAccountingAccountsQuery>(query =>
            query.LegalEntityId == "legal" && query.PageSize == 100 && query.Search == "cash" &&
            query.AccountType == 1 && query.IsActive == true && query.IsPostable == false && query.ParentAccountId == "parent"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("finance.accounts.view", true)]
    [InlineData("finance.accounts.create", false)]
    public async Task ProductionPermissionHandlerRequiresTheExactAccountPermission(string requested, bool expected)
    {
        var id = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim("admin", "true")], "test"));
        var cache = Substitute.For<IAdminPermissionCache>();
        cache.GetPermissionsAsync(id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "finance.accounts.view" }));
        cache.GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(new HashSet<string>()));
        var requirement = new PermissionRequiredAttribute(requested);
        var context = new AuthorizationHandlerContext([requirement], principal, null);

        await new PermissionAuthorizationHandler(cache).HandleAsync(context);

        Assert.Equal(expected, context.HasSucceeded);
    }
}
