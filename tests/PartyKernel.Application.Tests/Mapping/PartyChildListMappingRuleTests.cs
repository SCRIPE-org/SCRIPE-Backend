using AstraFlow.Mapper;
using AstraFlow.Assertions;
using NSubstitute;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Tests.Mapping;

public sealed class PartyChildMapsTests
{
    private readonly ISecureIdCodec _codec;
    private readonly SecureIdMapper _ids;

    public PartyChildMapsTests()
    {
        _codec = Substitute.For<ISecureIdCodec>();
        _codec.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        _ids = new SecureIdMapper(_codec);
    }

    [Fact]
    public void PartyPersonListResponse_includes_encrypted_party_id_and_created_at()
    {
        var entity = new PartyPerson
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            FirstName = "John",
            LastName = "Doe",
            FullName = "John Doe",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
        dto.FullName.Should().Be("John Doe");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void PartyPersonDetailResponse_never_exposes_internal_party_guid()
    {
        var entity = new PartyPerson { Id = Guid.NewGuid(), PartyId = Guid.NewGuid() };

        var dto = entity.ToResponse(_ids);

        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
        dto.EncryptedPartyId.Should().Be($"enc-{entity.PartyId}");
    }

    [Fact]
    public void PartyOrganizationListResponse_includes_encrypted_party_id_and_created_at()
    {
        var entity = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            LegalName = "Acme Corp",
            TaxId = "TAX-123",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
        dto.LegalName.Should().Be("Acme Corp");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void PartyOrganizationDetailResponse_never_exposes_internal_party_guid()
    {
        var entity = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            LegalName = "Acme",
        };

        var dto = entity.ToResponse(_ids);

        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
    }

    [Fact]
    public void PartyRoleListResponse_includes_encrypted_party_id_and_created_at()
    {
        var entity = new PartyRole
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            RoleType = PartyRoleType.Customer,
            ValidFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
        dto.RoleType.Should().Be("Customer");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void PartyRoleDetailResponse_never_exposes_internal_party_guid()
    {
        var entity = new PartyRole
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            RoleType = PartyRoleType.Customer,
        };

        var dto = entity.ToResponse(_ids);

        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
    }

    [Fact]
    public void ContactPointListResponse_includes_encrypted_party_id_and_created_at()
    {
        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            Type = ContactPointType.Email,
            Value = "test@example.com",
            IsPrimary = true,
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
        dto.Value.Should().Be("test@example.com");
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void ContactPointDetailResponse_includes_encrypted_party_id()
    {
        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            PartyId = Guid.NewGuid(),
            Type = ContactPointType.Email,
            Value = "test@example.com",
            IsPrimary = true,
        };

        var dto = entity.ToResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PartyId.Should().Be($"enc-{entity.PartyId}");
    }

    [Fact]
    public void MergeCandidateListResponse_includes_encrypted_primary_and_duplicate_party_ids_and_created_at()
    {
        var entity = new MergeCandidate
        {
            Id = Guid.NewGuid(),
            PrimaryPartyId = Guid.NewGuid(),
            DuplicatePartyId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
            MatchScore = 0.95m,
            Reason = "Exact name match",
            CreatedAt = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        var dto = entity.ToListResponse(_ids);

        dto.Id.Should().Be($"enc-{entity.Id}");
        dto.PrimaryPartyId.Should().Be($"enc-{entity.PrimaryPartyId}");
        dto.DuplicatePartyId.Should().Be($"enc-{entity.DuplicatePartyId}");
        dto.MatchScore.Should().Be(0.95m);
        dto.CreatedAt.Should().Be(entity.CreatedAt);
    }

    [Fact]
    public void MergeCandidateDetailResponse_never_exposes_internal_party_guids()
    {
        var entity = new MergeCandidate
        {
            Id = Guid.NewGuid(),
            PrimaryPartyId = Guid.NewGuid(),
            DuplicatePartyId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
        };

        var dto = entity.ToResponse(_ids);

        dto.PrimaryPartyId.Should().Be($"enc-{entity.PrimaryPartyId}");
        dto.DuplicatePartyId.Should().Be($"enc-{entity.DuplicatePartyId}");
    }
}
