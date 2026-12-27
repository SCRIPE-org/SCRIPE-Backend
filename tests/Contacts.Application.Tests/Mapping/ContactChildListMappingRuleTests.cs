using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using NSubstitute;

namespace Contacts.Application.Tests.Mapping;

public sealed class ContactChildListMappingRuleTests
{
    private readonly ISecureIdCodec _codec;
    private readonly SecureIdMapper _ids;

    public ContactChildListMappingRuleTests()
    {
        _codec = Substitute.For<ISecureIdCodec>();
        _codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        _ids = new SecureIdMapper(_codec);
    }

    [Fact]
    public void ContactPersonListResponse_includes_encrypted_contact_id_and_created_at()
    {
        var entity = new PersonProfile
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            FirstName = "John",
            LastName = "Doe",
            FullName = "John Doe",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
        dto.FullName.Should().Be("John Doe");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void ContactPersonDetailResponse_never_exposes_internal_contact_guid()
    {
        var entity = new PersonProfile { Id = Guid.NewGuid(), ContactId = Guid.NewGuid() };

        var dto = entity.ToResponse(_ids);

        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
        typeof(PersonProfileResponse).GetProperty("EncryptedContactId").Should().BeNull();
    }

    [Fact]
    public void ContactOrganizationListResponse_includes_encrypted_contact_id_and_created_at()
    {
        var entity = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            LegalName = "Acme Corp",
            TaxId = "TAX-123",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
        dto.LegalName.Should().Be("Acme Corp");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void ContactOrganizationDetailResponse_never_exposes_internal_contact_guid()
    {
        var entity = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            LegalName = "Acme",
        };

        var dto = entity.ToResponse(_ids);

        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
    }

    [Fact]
    public void ContactRoleListResponse_includes_encrypted_contact_id_and_created_at()
    {
        var entity = new ContactRole
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            RoleType = ContactRoleType.Customer,
            ValidFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
        dto.RoleType.Should().Be("Customer");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void ContactRoleDetailResponse_never_exposes_internal_contact_guid()
    {
        var entity = new ContactRole
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            RoleType = ContactRoleType.Customer,
        };

        var dto = entity.ToResponse(_ids);

        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
    }

    [Fact]
    public void ContactPointListResponse_includes_encrypted_contact_id_and_created_at()
    {
        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            Type = ContactPointType.Email,
            Value = "test@example.com",
            IsPrimary = true,
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
        dto.Value.Should().Be("test@example.com");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void ContactPointDetailResponse_includes_encrypted_contact_id()
    {
        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            Type = ContactPointType.Email,
            Value = "test@example.com",
            IsPrimary = true,
        };

        var dto = entity.ToResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.ContactId.Should().Be($"enc-{entity.ContactId}");
    }

    [Fact]
    public void MergeCandidateListResponse_includes_encrypted_primary_and_duplicate_contact_ids_and_created_at()
    {
        var entity = new ContactMergeCandidate
        {
            Id = Guid.NewGuid(),
            PrimaryContactId = Guid.NewGuid(),
            DuplicateContactId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
            MatchScore = 0.95m,
            Reason = "Exact name match",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PrimaryContactId.Should().Be($"enc-{entity.PrimaryContactId}");
        dto.DuplicateContactId.Should().Be($"enc-{entity.DuplicateContactId}");
        dto.MatchScore.Should().Be(0.95m);
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void MergeCandidateDetailResponse_never_exposes_internal_contact_guids()
    {
        var entity = new ContactMergeCandidate
        {
            Id = Guid.NewGuid(),
            PrimaryContactId = Guid.NewGuid(),
            DuplicateContactId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
        };

        var dto = entity.ToResponse(_ids);

        dto.PrimaryContactId.Should().Be($"enc-{entity.PrimaryContactId}");
        dto.DuplicateContactId.Should().Be($"enc-{entity.DuplicateContactId}");
    }
}
