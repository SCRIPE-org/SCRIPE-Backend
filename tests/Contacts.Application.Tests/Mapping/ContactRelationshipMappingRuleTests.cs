using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using NSubstitute;

namespace Contacts.Application.Tests.Mapping;

public sealed class ContactRelationshipMappingRuleTests
{
    [Fact]
    public void Detail_and_list_map_contact_endpoints_to_encrypted_canonical_ids()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        var ids = new SecureIdMapper(codec);
        var relation = new ContactRelationship
        {
            Id = Guid.NewGuid(),
            SourceContactId = Guid.NewGuid(),
            TargetContactId = Guid.NewGuid(),
            RelationshipType = ContactRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
        };

        var detail = relation.ToResponse(ids);
        var list = relation.ToListResponse(ids);

        detail.Id.Should().Be($"enc-{relation.Id}");
        detail.SourceContactId.Should().Be($"enc-{relation.SourceContactId}");
        detail.TargetContactId.Should().Be($"enc-{relation.TargetContactId}");
        list.SourceContactId.Should().Be(detail.SourceContactId);
        list.TargetContactId.Should().Be(detail.TargetContactId);
        list.CreatedAt.Should().Be(relation.CreatedAt);
    }
}
