using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Commands;

public sealed class BackfillBranchSearchNamesCommandTests
{
    private readonly IBranchRepository _branches = Substitute.For<IBranchRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    [Fact]
    public async Task Handle_RejectsNonOperatorWithoutReadingOrWriting()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await Handler()
            .Handle(new BackfillBranchSearchNamesCommand(100), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.TenantAccessDenied, result.Error.Code);
        await _branches
            .DidNotReceive()
            .BackfillNormalizedSearchNamesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task Handle_RejectsUnboundedBatchSize(int batchSize)
    {
        _currentUser.IsSuperAdmin.Returns(true);

        var result = await Handler()
            .Handle(new BackfillBranchSearchNamesCommand(batchSize), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        await _branches
            .DidNotReceive()
            .BackfillNormalizedSearchNamesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExecutesOneBoundedBatchForPlatformOperator()
    {
        _currentUser.IsSuperAdmin.Returns(true);
        _branches
            .BackfillNormalizedSearchNamesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(4);

        var result = await Handler()
            .Handle(new BackfillBranchSearchNamesCommand(200), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value);
        await _branches
            .Received(1)
            .BackfillNormalizedSearchNamesAsync(200, Arg.Any<CancellationToken>());
    }

    private BackfillBranchSearchNamesCommandHandler Handler() => new(_branches, _currentUser);
}
