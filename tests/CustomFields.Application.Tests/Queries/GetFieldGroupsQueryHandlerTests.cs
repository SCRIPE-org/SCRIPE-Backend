using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

public sealed class GetFieldGroupsQueryHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetFieldGroupsQueryHandler _handler;

    public GetFieldGroupsQueryHandlerTests()
    {
        // Every existing test targets "contacts.person" as a registered key -- default it here
        // (fix round 1, M-6's new registry check) so only the new negative tests need to
        // override it.
        _entityTypes.IsRegistered("contacts.person").Returns(true);

        _handler = new GetFieldGroupsQueryHandler(_repository, _mapper, _entityTypes, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedGroups_ForTheRequestedEntityType()
    {
        var query = new GetFieldGroupsQuery("contacts.person");
        var groups = new List<FieldGroup>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EntityTypeKey = "contacts.person",
                LabelEn = "Group A",
            },
        };
        var mapped = new List<FieldGroupResponse>
        {
            new("encrypted-id", "contacts.person", "group_a", "Group A", null, 0, false),
        };

        _repository
            .GetByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(groups);
        _mapper.Map<List<FieldGroupResponse>>(groups).Returns(mapped);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyList_WhenNoGroupsExistForTheEntityType()
    {
        // Fix round 1 (T-1): the mapper substitute is configured to pass through whatever
        // list it is handed, rather than unconditionally returning empty for Arg.Any --
        // so this proves the empty result actually came FROM the repository/mapper pipeline,
        // not from the mock's own hardcoded return value. A handler that ignored the
        // repository entirely (e.g. always returning a hardcoded empty list without ever
        // calling GetByEntityTypeAsync) fails the Received assertion below.
        var query = new GetFieldGroupsQuery("contacts.person");
        _repository
            .GetByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<FieldGroup>());
        _mapper
            .Map<List<FieldGroupResponse>>(Arg.Any<List<FieldGroup>>())
            .Returns(ci =>
                ci.Arg<List<FieldGroup>>()
                    .Select(g => new FieldGroupResponse(
                        g.Id.ToString(),
                        g.EntityTypeKey,
                        g.StableKey,
                        g.LabelEn,
                        g.LabelAr,
                        g.SortOrder,
                        g.TenantId is null
                    ))
                    .ToList()
            );

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
        await _repository
            .Received(1)
            .GetByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        // Fix round 1 (M-6): matches CreateFieldGroupCommandHandler's own registry gate --
        // a bogus/unregistered key must fail loudly (400), not silently return an empty 200.
        var query = new GetFieldGroupsQuery("not.a.real.type");
        _entityTypes.IsRegistered("not.a.real.type").Returns(false);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceive()
            .GetByEntityTypeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeKeyIsEmpty()
    {
        // Covers the "omitted query parameter" case: an empty/whitespace key is never a
        // registered entity type, so it fails the same registry gate as a bogus one.
        var query = new GetFieldGroupsQuery("");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceive()
            .GetByEntityTypeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
