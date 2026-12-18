using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.Commands.Menu;
using global::Identity.Application.DTOs.Menu;
using global::Identity.Application.Queries.Menu;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class MenusControllerNavigationZeroWriteTests
{
    [Fact]
    public async Task GetAuthorizedWorkspaces_DoesNotDispatchBootstrapAdminPinsWriteCommand()
    {
        var sender = Substitute.For<ISender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        sender
            .Send(Arg.Any<GetAuthorizedWorkspacesQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<WorkspaceStub>>(
                    new List<WorkspaceStub>
                    {
                        new(
                            WorkspaceId: "ws-crm",
                            WorkspaceKey: "crm",
                            WorkspaceNameEn: "CRM",
                            WorkspaceNameAr: "إدارة العملاء",
                            WorkspaceIcon: "Users",
                            WorkspaceSortOrder: 1,
                            ColorHue: null,
                            ColorChroma: null,
                            WorkspaceType: "Module",
                            EffectiveHomeRoute: "/crm",
                            AccessibleItemCount: 5,
                            IsPinned: true,
                            PinSortOrder: 0
                        ),
                    }
                )
            );

        var controller = new MenusController(sender, idEncryption);

        var result = await controller.GetAuthorizedWorkspaces();

        result.Should().BeOfType<OkObjectResult>();
        await sender
            .Received(1)
            .Send(Arg.Any<GetAuthorizedWorkspacesQuery>(), Arg.Any<CancellationToken>());
        await sender
            .DidNotReceive()
            .Send(Arg.Any<BootstrapAdminPinsCommand>(), Arg.Any<CancellationToken>());
    }
}
