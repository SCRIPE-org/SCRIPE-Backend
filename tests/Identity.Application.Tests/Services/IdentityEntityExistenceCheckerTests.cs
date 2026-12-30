using AstraFlow.Assertions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Services;

public sealed class IdentityEntityExistenceCheckerTests
{
    private readonly ICustomerAccountRepository _customerAccounts =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IUserGroupRepository _userGroups = Substitute.For<IUserGroupRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IdentityEntityExistenceChecker _checker;

    public IdentityEntityExistenceCheckerTests()
    {
        _checker = new IdentityEntityExistenceChecker(_customerAccounts, _userGroups, _users);
    }

    [Fact]
    public async Task ExistsBatchAsync_ShouldReturnOnlyTheIdsThatExist()
    {
        var existingId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        _users
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { existingId });

        var result = await _checker.ExistsBatchAsync(
            "identity.user",
            [existingId, missingId],
            tenantId: null,
            CancellationToken.None
        );

        result.Should().BeEquivalentTo(new HashSet<Guid> { existingId });
    }

    [Fact]
    public async Task ExistsBatchAsync_ShouldReturnEmptySet_ForUnknownKey()
    {
        var result = await _checker.ExistsBatchAsync(
            "bogus.key",
            [Guid.NewGuid()],
            tenantId: null,
            CancellationToken.None
        );

        result.Should().BeEmpty();
        await _users
            .DidNotReceiveWithAnyArgs()
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExistsBatchAsync_ShouldReturnEmptySet_WhenNoIdsRequested()
    {
        var result = await _checker.ExistsBatchAsync(
            "identity.user",
            [],
            tenantId: null,
            CancellationToken.None
        );

        result.Should().BeEmpty();
        await _users
            .DidNotReceiveWithAnyArgs()
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
