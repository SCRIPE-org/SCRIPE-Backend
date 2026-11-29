using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace PartyKernel.Application.Tests.Queries;

public sealed class ContactPointQueryCachePolicyTests
{
    [Fact]
    public async Task DetailQuery_BypassesSharedResponseCacheBecauseFlsIsResolvedPerRequest()
    {
        var cache = Substitute.For<ICacheService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var behavior = new CachingBehavior<GetContactPointByIdQuery, Result<ContactPointResponse>>(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetContactPointByIdQuery, Result<ContactPointResponse>>
            >.Instance
        );
        var response = Result.Success(
            new ContactPointResponse(
                "opaque-contact-id",
                "opaque-party-id",
                "Email",
                null,
                false,
                DateTime.UtcNow,
                null
            )
        );
        RequestHandlerDelegate<Result<ContactPointResponse>> next = () => Task.FromResult(response);

        var actual = await behavior.Handle(
            new GetContactPointByIdQuery(Guid.NewGuid()),
            next,
            CancellationToken.None
        );

        actual.Should().BeSameAs(response);
        cache.ReceivedCalls().Should().BeEmpty();
    }
}
