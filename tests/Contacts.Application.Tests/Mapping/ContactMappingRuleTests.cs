using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using NSubstitute;

namespace Contacts.Application.Tests.Mapping;

public sealed class ContactMappingRuleTests
{
    [Fact]
    public void Detail_and_list_encrypt_linked_identity_references()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        var ids = new SecureIdMapper(codec);
        var entity = new Contacts.Domain.Entities.Contact
        {
            Id = Guid.NewGuid(),
            Type = ContactType.Person,
            DisplayName = "Mina",
            LinkedUserId = Guid.NewGuid(),
            LinkedCustomerAccountId = Guid.NewGuid(),
        };

        var detail = entity.ToResponse(ids);
        var list = entity.ToListResponse(ids);

        detail.Id.Should().Be($"enc-{entity.Id}");
        detail.LinkedUserId.Should().Be($"enc-{entity.LinkedUserId}");
        detail.LinkedCustomerAccountId.Should().Be($"enc-{entity.LinkedCustomerAccountId}");
        list.LinkedUserId.Should().Be(detail.LinkedUserId);
        list.LinkedCustomerAccountId.Should().Be(detail.LinkedCustomerAccountId);
    }

    [Fact]
    public void Detail_and_list_keep_absent_linked_references_null()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        var ids = new SecureIdMapper(codec);
        var entity = new Contacts.Domain.Entities.Contact
        {
            Id = Guid.NewGuid(),
            Type = ContactType.Organization,
            DisplayName = "Sports Org",
        };

        var detail = entity.ToResponse(ids);
        var list = entity.ToListResponse(ids);

        detail.LinkedUserId.Should().BeNull();
        detail.LinkedCustomerAccountId.Should().BeNull();
        list.LinkedUserId.Should().BeNull();
        list.LinkedCustomerAccountId.Should().BeNull();
    }
}
