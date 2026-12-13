using System.Reflection;
using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class AccountingPeriodsControllerTests
{
    [Theory]
    [InlineData(nameof(AccountingPeriodsController.GetAll), "finance.periods.view")]
    [InlineData(nameof(AccountingPeriodsController.GetById), "finance.periods.view")]
    [InlineData(nameof(AccountingPeriodsController.Create), "finance.periods.create")]
    [InlineData(nameof(AccountingPeriodsController.Update), "finance.periods.update")]
    [InlineData(nameof(AccountingPeriodsController.Close), "finance.periods.close")]
    [InlineData(nameof(AccountingPeriodsController.Reopen), "finance.periods.reopen")]
    [InlineData(nameof(AccountingPeriodsController.Lock), "finance.periods.lock")]
    public void ActionsDeclareTheirSpecificPermission(string actionName, string permission)
    {
        var controller = typeof(AccountingPeriodsController);
        Assert.Null(controller.GetCustomAttribute<NonControllerAttribute>());
        Assert.NotEmpty(controller.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(controller.GetCustomAttribute<AdminOnlyAttribute>());
        Assert.Equal("finance.periods", controller.GetCustomAttribute<API.Filters.ResourceAttribute>()?.ResourceName);
        Assert.Contains(
            controller.GetMethod(actionName)!.GetCustomAttributes<PermissionRequiredAttribute>(),
            attribute => attribute.Permission == permission
        );
    }

    [Fact]
    public async Task ListClampsPageSizeAndForwardsFilters()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetAccountingPeriodsQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AccountingPeriodListResponse>>>(Error.Forbidden("FORBIDDEN", "Denied")));
        var controller = new AccountingPeriodsController(sender);

        var response = await controller.GetAll("legal", 1, 500, "jan", 2026, 1);

        Assert.Equal(403, Assert.IsType<ObjectResult>(response).StatusCode);
        await sender.Received(1).Send(
            Arg.Is<GetAccountingPeriodsQuery>(query =>
                query.LegalEntityId == "legal"
                && query.PageSize == 100
                && query.Search == "jan"
                && query.FiscalYear == 2026
                && query.Status == 1),
            Arg.Any<CancellationToken>()
        );
    }
}
