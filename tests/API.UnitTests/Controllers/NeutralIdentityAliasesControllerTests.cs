using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Verifies domain-neutral alias forwarding (<c>OrganizationAffiliation</c>, <c>OperationalScopeMode</c>)
/// on Account and Tenant settings controllers while preserving legacy parameter compatibility.
/// </summary>
public sealed class NeutralIdentityAliasesControllerTests
{
    [Fact]
    public async Task NeutralAliases_InAccountAndTenantRequests_ForwardToHandlersCleanly()
    {
        var adminId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<UpdateTenantSettingsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        mediator
            .Send(Arg.Any<UpdateCurrentTenantSettingsCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var tenantsController = new API.Controllers.TenantsController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICurrentUser>(),
            Substitute.For<ILogger<API.Controllers.TenantsController>>()
        );
        await tenantsController.UpdateTenantSettings(
            "t1",
            new UpdateTenantSettingsRequest
            {
                OperationalScopeMode = VenueOperatorScopeMode.Restricted,
            }
        );
        await mediator
            .Received(1)
            .Send(
                Arg.Is<UpdateTenantSettingsCommand>(c =>
                    c.VenueOperatorScopeMode == VenueOperatorScopeMode.Restricted
                ),
                Arg.Any<CancellationToken>()
            );

        var customController = new API.Controllers.CustomizationController(
            mediator,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IDownloadService>(),
            Substitute.For<ILogger<API.Controllers.CustomizationController>>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        var rejectedRes = await customController.UpdateCurrentTenantSettings(
            new UpdateTenantSettingsRequest
            {
                OperationalScopeMode = VenueOperatorScopeMode.Restricted,
            }
        );
        rejectedRes.Should().BeOfType<ObjectResult>();
        ((ObjectResult)rejectedRes).StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<UpdateCurrentTenantSettingsCommand>(), Arg.Any<CancellationToken>());

        var acctCurrentUser = Substitute.For<ICurrentUser>();
        acctCurrentUser.Id.Returns(adminId);
        var acctMediator = Substitute.For<ISender>();
        UpdateAccountDossierCommand? sentDossierCmd = null;
        acctMediator
            .Send(Arg.Any<UpdateAccountDossierCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                sentDossierCmd = ci.Arg<UpdateAccountDossierCommand>();
                return Result.Failure<AccountDossierDto>(Error.Validation("noop", "noop"));
            });

        var accountController = new API.Controllers.AccountController(acctMediator, acctCurrentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        await accountController.UpdateDossier(
            new UpdateAccountDossierRequest("Ali", "Nour", null, ClubAffiliation: "Legacy")
            {
                OrganizationAffiliation = "Neutral Org",
            },
            CancellationToken.None
        );
        sentDossierCmd.Should().NotBeNull();
        sentDossierCmd!.ClubAffiliation.Should().Be("Neutral Org");
    }
}
