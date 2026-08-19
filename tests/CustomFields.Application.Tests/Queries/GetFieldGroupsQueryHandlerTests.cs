using AstraFlow.Mapper;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Queries;

public sealed class GetFieldGroupsQueryHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly GetFieldGroupsQueryHandler _handler;

    public GetFieldGroupsQueryHandlerTests()
    {
        _handler = new GetFieldGroupsQueryHandler(_repository, _mapper);
    }

    [Fact]
    public async Task Handle_ShouldReturnMappedGroups_ForTheRequestedEntityType()
    {
        var query = new GetFieldGroupsQuery("party.person");
        var groups = new List<FieldGroup>
        {
            new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", LabelEn = "Group A" },
        };
        var mapped = new List<FieldGroupResponse>
        {
            new("encrypted-id", "party.person", "Group A", null, 0, false),
        };

        _repository.GetByEntityTypeAsync("party.person", Arg.Any<CancellationToken>()).Returns(groups);
        _mapper.Map<List<FieldGroupResponse>>(groups).Returns(mapped);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyList_WhenNoGroupsExistForTheEntityType()
    {
        var query = new GetFieldGroupsQuery("party.person");
        _repository.GetByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<FieldGroup>());
        _mapper.Map<List<FieldGroupResponse>>(Arg.Any<List<FieldGroup>>()).Returns(new List<FieldGroupResponse>());

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}
