using AstraFlow.Mapper;
using AstraFlow.Assertions;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Mapping;

public sealed class PartyRelationshipMapsTests
{
    [Fact]
    public void Detail_and_list_map_party_endpoints_to_encrypted_canonical_ids()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        var ids = new SecureIdMapper(codec);
        var relation = new PartyRelationship
        {
            Id = Guid.NewGuid(),
            SourcePartyId = Guid.NewGuid(),
            TargetPartyId = Guid.NewGuid(),
            RelationshipType = PartyRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
        };

        var detail = relation.ToResponse(ids);
        var list = relation.ToListResponse(ids);

        detail.Id.Should().Be($"enc-{relation.Id}");
        detail.SourcePartyId.Should().Be($"enc-{relation.SourcePartyId}");
        detail.TargetPartyId.Should().Be($"enc-{relation.TargetPartyId}");
        list.SourcePartyId.Should().Be(detail.SourcePartyId);
        list.TargetPartyId.Should().Be(detail.TargetPartyId);
        list.CreatedAt.Should().Be(relation.CreatedAt);
    }
}
