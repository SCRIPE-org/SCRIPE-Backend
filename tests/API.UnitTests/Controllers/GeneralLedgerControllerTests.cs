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

public sealed class GeneralLedgerControllerTests
{
    [Fact]
    public async Task DeclaresFinanceModuleAndPermissionsAndBoundsPagination()
    {
        var moduleAttr = (BelongsToModuleAttribute?)Attribute.GetCustomAttribute(
            typeof(GeneralLedgerController),
            typeof(BelongsToModuleAttribute)
        );
        Assert.Equal("Finance", moduleAttr?.ModuleName);

        var getAttr = (PermissionRequiredAttribute?)Attribute.GetCustomAttribute(
            typeof(GeneralLedgerController).GetMethod(nameof(GeneralLedgerController.Get))!,
            typeof(PermissionRequiredAttribute)
        );
        Assert.Equal("finance.ledger.view", getAttr?.Permission);

        var mediator = Substitute.For<ISender>();
        var emptyResponse = new GeneralLedgerResponse(
            "le", "acc", "1010", "Cash", "نقدية", 1, 1, null, null, "EGP", 0m, 0m, 0m, 0m, 0m, 0m, 0, 1, 200, []
        );
        mediator.Send(Arg.Any<GetGeneralLedgerQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<GeneralLedgerResponse>.Success(emptyResponse));

        var controller = new GeneralLedgerController(mediator);
        var result = await controller.Get("le", "acc", page: 0, pageSize: 9999);
        Assert.IsType<OkObjectResult>(result);
        await mediator.Received(1).Send(
            Arg.Is<GetGeneralLedgerQuery>(q => q.Page == 1 && q.PageSize == 200),
            Arg.Any<CancellationToken>()
        );
    }
}
