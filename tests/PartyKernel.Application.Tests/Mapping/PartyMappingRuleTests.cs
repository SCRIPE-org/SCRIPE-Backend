using AstraFlow.Mapper;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Mapping;

public sealed class PartyMappingRuleTests
{
    [Fact]
    public void Detail_and_list_encrypt_linked_identity_references()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        var mapper = new AstraFlowObjectMapper([new PartyMappingRule(new SecureIdMapper(codec))]);
        var entity = new PartyKernel.Domain.Entities.Party
        {
            Id = Guid.NewGuid(),
            Type = PartyType.Person,
            DisplayName = "Mina",
            LinkedAdminId = Guid.NewGuid(),
            LinkedUserId = Guid.NewGuid(),
        };

        var detail = mapper.Map<PartyResponse>(entity);
        var list = mapper.Map<PartyListResponse>(entity);

        detail.Id.Should().Be($"enc-{entity.Id}");
        detail.LinkedAdminId.Should().Be($"enc-{entity.LinkedAdminId}");
        detail.LinkedUserId.Should().Be($"enc-{entity.LinkedUserId}");
        list.LinkedAdminId.Should().Be(detail.LinkedAdminId);
        list.LinkedUserId.Should().Be(detail.LinkedUserId);
    }

    [Fact]
    public void Detail_and_list_keep_absent_linked_references_null()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        var mapper = new AstraFlowObjectMapper([new PartyMappingRule(new SecureIdMapper(codec))]);
        var entity = new PartyKernel.Domain.Entities.Party
        {
            Id = Guid.NewGuid(),
            Type = PartyType.Organization,
            DisplayName = "Sports Org",
        };

        var detail = mapper.Map<PartyResponse>(entity);
        var list = mapper.Map<PartyListResponse>(entity);

        detail.LinkedAdminId.Should().BeNull();
        detail.LinkedUserId.Should().BeNull();
        list.LinkedAdminId.Should().BeNull();
        list.LinkedUserId.Should().BeNull();
    }
}
