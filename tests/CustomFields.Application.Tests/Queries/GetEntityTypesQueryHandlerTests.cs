using Core.Application.Abstractions;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Queries;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Tests.Queries;

public sealed class GetEntityTypesQueryHandlerTests
{
    private readonly IEntityTypeRegistry _registry = Substitute.For<IEntityTypeRegistry>();
    private readonly GetEntityTypesQueryHandler _handler;

    public GetEntityTypesQueryHandlerTests()
    {
        _handler = new GetEntityTypesQueryHandler(_registry);
    }

    [Fact]
    public async Task Handle_ShouldReturnAllRegisteredEntityTypes()
    {
        // Arrange
        var query = new GetEntityTypesQuery();
        var registeredItems = new List<EntityTypeItem>
        {
            new("party.person", "PartyKernel", "Party Person", "الشخص", "party-people"),
            new("hrms.staff-member", "Hrms", "Staff Member", "الموظف", "staff-members")
        };

        _registry.GetAll().Returns(registeredItems);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Key.Should().Be("party.person");
        result.Value[0].DisplayNameEn.Should().Be("Party Person");
        result.Value[0].DisplayNameAr.Should().Be("الشخص");
        result.Value[1].Key.Should().Be("hrms.staff-member");
    }
}
