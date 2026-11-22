using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>Authorization coverage for the operator-only OrganizationCore search backfill.</summary>
public sealed class OrganizationCoreSearchBackfillAuthorizationTests
{
    [Fact]
    [AuthorizationRefusal(
        typeof(BackfillBranchSearchNamesCommandHandler),
        "Only a platform operator may run the bounded branch-search backfill"
    )]
    public async Task Backfill_RejectsNonOperatorBeforeRepositoryAccess()
    {
        var repository = Substitute.For<IBranchRepository>();
        var caller = Substitute.For<ICurrentUser>();
        caller.IsSuperAdmin.Returns(false);

        var result = await new BackfillBranchSearchNamesCommandHandler(repository, caller).Handle(
            new BackfillBranchSearchNamesCommand(100),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.TenantAccessDenied, result.Error.Code);
        await repository
            .DidNotReceive()
            .BackfillNormalizedSearchNamesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Backfill_AllowsPlatformOperatorToRunBoundedBatch()
    {
        var repository = Substitute.For<IBranchRepository>();
        var caller = Substitute.For<ICurrentUser>();
        caller.IsSuperAdmin.Returns(true);
        repository.BackfillNormalizedSearchNamesAsync(200, Arg.Any<CancellationToken>()).Returns(3);

        var result = await new BackfillBranchSearchNamesCommandHandler(repository, caller).Handle(
            new BackfillBranchSearchNamesCommand(200),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value);
        await repository
            .Received(1)
            .BackfillNormalizedSearchNamesAsync(200, Arg.Any<CancellationToken>());
    }
}
