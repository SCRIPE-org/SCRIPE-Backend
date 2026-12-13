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

public sealed class JournalEntriesControllerTests
{
    [Theory]
    [InlineData(nameof(JournalEntriesController.GetAll), "finance.journals.view")]
    [InlineData(nameof(JournalEntriesController.GetById), "finance.journals.view")]
    [InlineData(nameof(JournalEntriesController.Create), "finance.journals.create")]
    [InlineData(nameof(JournalEntriesController.Update), "finance.journals.update")]
    [InlineData(nameof(JournalEntriesController.Approve), "finance.journals.approve")]
    [InlineData(nameof(JournalEntriesController.Post), "finance.journals.post")]
    [InlineData(nameof(JournalEntriesController.Reverse), "finance.journals.reverse")]
    [InlineData(nameof(JournalEntriesController.Delete), "finance.journals.delete")]
    public void ActionsDeclareTheirSpecificPermission(string actionName, string permission)
    {
        var controller = typeof(JournalEntriesController);
        Assert.Null(controller.GetCustomAttribute<NonControllerAttribute>());
        Assert.NotEmpty(controller.GetCustomAttributes<AuthorizeAttribute>());
        Assert.NotNull(controller.GetCustomAttribute<AdminOnlyAttribute>());
        Assert.Equal("finance.journals", controller.GetCustomAttribute<API.Filters.ResourceAttribute>()?.ResourceName);
        Assert.Contains(
            controller.GetMethod(actionName)!.GetCustomAttributes<PermissionRequiredAttribute>(),
            attribute => attribute.Permission == permission
        );
    }

    [Fact]
    public async Task ListClampsPageSizeAndForwardsFilters()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetJournalEntriesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<JournalEntryListResponse>>>(Error.Forbidden("FORBIDDEN", "Denied")));
        var controller = new JournalEntriesController(sender);

        var response = await controller.GetAll("legal", 1, 500, "cash", "period-1", 1);

        Assert.Equal(403, Assert.IsType<ObjectResult>(response).StatusCode);
        await sender.Received(1).Send(
            Arg.Is<GetJournalEntriesQuery>(query =>
                query.LegalEntityId == "legal"
                && query.PageSize == 100
                && query.Search == "cash"
                && query.AccountingPeriodId == "period-1"
                && query.Status == 1),
            Arg.Any<CancellationToken>()
        );
    }
}
