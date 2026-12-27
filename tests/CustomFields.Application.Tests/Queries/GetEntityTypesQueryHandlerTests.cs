using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using NSubstitute;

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
            new("contacts.person", "Contacts", "Contact Person", "الشخص", "person-profiles"),
            new("hrms.staff-member", "Hrms", "Staff Member", "الموظف", "staff-members"),
        };

        _registry.GetAll().Returns(registeredItems);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].Key.Should().Be("contacts.person");
        result.Value[0].DisplayNameEn.Should().Be("Contact Person");
        result.Value[0].DisplayNameAr.Should().Be("الشخص");
        result.Value[1].Key.Should().Be("hrms.staff-member");
    }

    [Fact]
    public async Task Handle_ShouldProjectThePermissionResource_ForEveryEntityType()
    {
        // Tier 1 slice 7. The registry has always carried PermissionResource; this
        // projection dropped it, and that omission is exactly what left the frontend
        // unable to map a permission resource (what restrictions are keyed on) to its
        // entity types (what custom fields are defined on). The restricted-field picker
        // cannot offer real field names without it.
        _registry
            .GetAll()
            .Returns(
                new List<EntityTypeItem>
                {
                    new("contacts.person", "Contacts", "Contact Person", "الشخص", "person-profiles"),
                    new("hrms.staff-member", "Hrms", "Staff Member", "الموظف", "staff-members"),
                }
            );

        var result = await _handler.Handle(new GetEntityTypesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value[0].PermissionResource.Should().Be("person-profiles");
        result.Value[1].PermissionResource.Should().Be("staff-members");
    }

    [Fact]
    public async Task Handle_ShouldPreserveAOneToManyResourceMapping()
    {
        // `media.medias` and `media.file` really do share one resource today, so a
        // consumer resolving a resource must union across every entity type reporting
        // it rather than stopping at the first match. Pinned here because a projection
        // that deduplicated by resource would look tidier and silently drop half the
        // custom fields the picker should offer.
        _registry
            .GetAll()
            .Returns(
                new List<EntityTypeItem>
                {
                    new("media.medias", "Media", "Media", "الوسائط", "medias"),
                    new("media.file", "Media", "File", "ملف", "medias"),
                }
            );

        var result = await _handler.Handle(new GetEntityTypesQuery(), CancellationToken.None);

        result.Value.Should().HaveCount(2);
        result.Value.All(item => item.PermissionResource == "medias").Should().BeTrue();
        result.Value.Select(item => item.Key).Should().BeEquivalentTo("media.medias", "media.file");
    }
}
