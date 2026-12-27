using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.CustomerAccount;
using Identity.Domain.Interfaces;
using NSubstitute;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Tests.Auth;

public sealed class CustomerAccountProfileTests
{
    [Theory]
    [InlineData("user")]
    [InlineData("user")]
    [InlineData("different-context")]
    [InlineData("different-tenant")]
    [InlineData("inactive")]
    public async Task CurrentProfileRejectsWrongPrincipalOrTenantBeforeMapping(string scenario)
    {
        var id = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var actor = Substitute.For<ICurrentUser>();
        actor.IsAuthenticated.Returns(true);
        actor.IsOperationalUser.Returns(scenario == "user");
        actor
            .GetClaim("principal_type")
            .Returns(scenario is "user" or "user" ? scenario : "customer_account");
        actor.Id.Returns(id);
        actor.ClaimTenantId.Returns(tenant);
        actor.TenantId.Returns(scenario == "different-context" ? Guid.NewGuid() : tenant);
        var accounts = Substitute.For<ICustomerAccountRepository>();
        accounts
            .GetByIdAsync(id, CancellationToken.None)
            .Returns(
                new CustomerAccountEntity
                {
                    TenantId = scenario == "different-tenant" ? Guid.NewGuid() : tenant,
                    IsActive = scenario != "inactive",
                }
            );
        var mapper = Substitute.For<IMapper>();
        var handler = new GetCurrentCustomerAccountQueryHandler(
            accounts,
            actor,
            mapper,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetCurrentCustomerAccountQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        mapper.ReceivedCalls().Any().Should().BeFalse();
        var shouldRead = scenario is "different-tenant" or "inactive";
        await accounts.Received(shouldRead ? 1 : 0).GetByIdAsync(id, CancellationToken.None);
    }
}
