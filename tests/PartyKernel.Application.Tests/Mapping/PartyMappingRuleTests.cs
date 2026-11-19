using AstraFlow.Assertions;
using AstraFlow.Mapper;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Mapping;

public sealed class PartyMapsTests
{
    [Fact]
    public void Detail_and_list_encrypt_linked_identity_references()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        var ids = new SecureIdMapper(codec);
        var entity = new PartyKernel.Domain.Entities.Party
        {
            Id = Guid.NewGuid(),
            Type = PartyType.Person,
            DisplayName = "Mina",
            LinkedAdminId = Guid.NewGuid(),
            LinkedUserId = Guid.NewGuid(),
        };

        var detail = entity.ToResponse(ids);
        var list = entity.ToListResponse(ids);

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
        var ids = new SecureIdMapper(codec);
        var entity = new PartyKernel.Domain.Entities.Party
        {
            Id = Guid.NewGuid(),
            Type = PartyType.Organization,
            DisplayName = "Sports Org",
        };

        var detail = entity.ToResponse(ids);
        var list = entity.ToListResponse(ids);

        detail.LinkedAdminId.Should().BeNull();
        detail.LinkedUserId.Should().BeNull();
        list.LinkedAdminId.Should().BeNull();
        list.LinkedUserId.Should().BeNull();
    }
}
