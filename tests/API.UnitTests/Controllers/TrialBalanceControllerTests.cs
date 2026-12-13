using API.Controllers;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class TrialBalanceControllerTests
{
    [Fact]
    public async Task DeclaresFinanceModuleAndPermissionsAndForwardsFilters()
    {
        var moduleAttr = (BelongsToModuleAttribute?)Attribute.GetCustomAttribute(
            typeof(TrialBalanceController),
            typeof(BelongsToModuleAttribute)
        );
        Assert.Equal("Finance", moduleAttr?.ModuleName);

        var getAttr = (PermissionRequiredAttribute?)Attribute.GetCustomAttribute(
            typeof(TrialBalanceController).GetMethod(nameof(TrialBalanceController.Get))!,
            typeof(PermissionRequiredAttribute)
        );
        Assert.Equal("finance.trial-balance.view", getAttr?.Permission);

        var mediator = Substitute.For<ISender>();
        var emptyResponse = new TrialBalanceResponse(
            "le", 2026, null, null, null, "EGP", false, true, 0m, 0m, 0m, 0m, 0m, 0m, true, []
        );
        mediator.Send(Arg.Any<GetTrialBalanceQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<TrialBalanceResponse>.Success(emptyResponse));

        var controller = new TrialBalanceController(mediator);
        var result = await controller.Get("le", fiscalYear: 2026);
        Assert.IsType<OkObjectResult>(result);
        await mediator.Received(1).Send(
            Arg.Is<GetTrialBalanceQuery>(q => q.FiscalYear == 2026 && q.IncludeHierarchy),
            Arg.Any<CancellationToken>()
        );
    }
}
