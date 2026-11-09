using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Queries;

public sealed class GetContactPointsQueryHandlerTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRestrictedFieldsResolver _restrictions =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly GetContactPointsQueryHandler _handler;

    public GetContactPointsQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        _handler = new GetContactPointsQueryHandler(
            _repository,
            _mapper,
            _currentUser,
            _restrictions
        );
    }

    [Fact]
    public async Task Handle_masks_contact_value_when_restricted()
    {
        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            Value = "private@example.test",
        };
        _repository
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<ContactPoint>)[entity], 1));
        _mapper
            .Map<List<ContactPointListResponse>>(Arg.Any<IReadOnlyList<ContactPoint>>())
            .Returns([
                new(
                    "opaque-contact-id",
                    "opaque-party-id",
                    "Email",
                    entity.Value,
                    false,
                    DateTime.UtcNow
                ),
            ]);
        _restrictions
            .GetRestrictedFieldsAsync("contact-points", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["Value"], StringComparer.OrdinalIgnoreCase))
            );

        var result = await _handler.Handle(new(), default);

        Assert.True(result.IsSuccess);
        Assert.Null(Assert.Single(result.Value.Items).Value);
    }

    [Fact]
    public async Task Handle_rejects_search_when_contact_value_is_restricted()
    {
        _restrictions
            .GetRestrictedFieldsAsync("contact-points", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["Value"], StringComparer.OrdinalIgnoreCase))
            );

        var result = await _handler.Handle(new(Search: "private"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public async Task Handle_rejects_invalid_paging_before_repository_access(int page, int pageSize)
    {
        var result = await _handler.Handle(new(page, pageSize), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_requires_tenant_before_repository_access()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new(), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
