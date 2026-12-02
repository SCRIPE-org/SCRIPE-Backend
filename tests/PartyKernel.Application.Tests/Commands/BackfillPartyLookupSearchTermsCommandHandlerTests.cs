using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;

namespace PartyKernel.Application.Tests.Commands;

public sealed class BackfillPartyLookupSearchTermsCommandHandlerTests
{
    [Fact]
    public async Task Backfill_requires_platform_operator()
    {
        var reader = Substitute.For<IPartyEntityLookupReader>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(false);
        var handler = new BackfillPartyLookupSearchTermsCommandHandler(reader, currentUser);

        var result = await handler.Handle(
            new BackfillPartyLookupSearchTermsCommand(200),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.TenantAccessDenied, result.Error.Code);
        await reader.DidNotReceive().BackfillAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task Backfill_rejects_out_of_range_batch_sizes(int batchSize)
    {
        var reader = Substitute.For<IPartyEntityLookupReader>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(true);
        var handler = new BackfillPartyLookupSearchTermsCommandHandler(reader, currentUser);

        var result = await handler.Handle(
            new BackfillPartyLookupSearchTermsCommand(batchSize),
            CancellationToken.None
        );

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        await reader.DidNotReceive().BackfillAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Backfill_returns_count_from_reader_for_operator_resume_protocol()
    {
        var reader = Substitute.For<IPartyEntityLookupReader>();
        reader.BackfillAsync(200, Arg.Any<CancellationToken>()).Returns(17);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(true);
        var handler = new BackfillPartyLookupSearchTermsCommandHandler(reader, currentUser);

        var result = await handler.Handle(
            new BackfillPartyLookupSearchTermsCommand(200),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(17, result.Value);
        await reader.Received(1).BackfillAsync(200, Arg.Any<CancellationToken>());
    }
}
