using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Infrastructure.Services;

namespace PartyKernel.Application.Tests.Services;

public class PartyKernelContractIntegrityTests
{
    private readonly IPartyRepository _parties = Substitute.For<IPartyRepository>();
    private readonly IPartyPersonRepository _people = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyRelationshipRepository _relationships =
        Substitute.For<IPartyRelationshipRepository>();
    private readonly IContactPointRepository _contactPoints =
        Substitute.For<IContactPointRepository>();
    private readonly IPartyPersonCreateReceiptRepository _receipts =
        Substitute.For<IPartyPersonCreateReceiptRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();

    private readonly PartyKernelContract _sut;

    public PartyKernelContractIntegrityTests()
    {
        _sut = new PartyKernelContract(
            _parties,
            _people,
            _relationships,
            _contactPoints,
            _receipts,
            _unitOfWork
        );
    }

    [Fact]
    public async Task GetOrCreatePersonParty_SearchBeforeCreate_FindsExistingPersonByPhone()
    {
        var tenantId = Guid.NewGuid();
        var existingPartyId = Guid.NewGuid();
        var phone = "+966501112233";

        var matchingContact = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = existingPartyId,
            Type = ContactPointType.Phone,
            Value = phone,
        };

        _contactPoints
            .GetPagedAsync(1, 20, phone, Arg.Any<CancellationToken>())
            .Returns((new List<ContactPoint> { matchingContact }, 1));

        var result = await _sut.GetOrCreatePersonPartyAsync(
            tenantId,
            "Omar Al-Mansoor",
            "Omar",
            "Al-Mansoor",
            null,
            false,
            phone: phone
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingPartyId);

        // Verify no duplicate party was created
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _people
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyPerson>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrCreatePersonParty_SearchBeforeCreate_FindsExistingPersonByNameAndBirthDate()
    {
        var tenantId = Guid.NewGuid();
        var existingPartyId = Guid.NewGuid();
        var dob = new DateOnly(2014, 5, 20);

        var existingPerson = new PartyPerson
        {
            TenantId = tenantId,
            PartyId = existingPartyId,
            FullName = "Tariq Aziz",
            DateOfBirth = DateTime.SpecifyKind(dob.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
        };

        _contactPoints
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((new List<ContactPoint>(), 0));

        _people
            .GetPagedAsync(1, 100, "Tariq Aziz", Arg.Any<CancellationToken>())
            .Returns((new List<PartyPerson> { existingPerson }, 1));

        var result = await _sut.GetOrCreatePersonPartyAsync(
            tenantId,
            "Tariq Aziz",
            "Tariq",
            "Aziz",
            dob,
            isMinor: true
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingPartyId);

        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrCreatePersonParty_IdempotentRetryWithKey_ReturnsExistingPartyFromReceipt()
    {
        var tenantId = Guid.NewGuid();
        var existingPartyId = Guid.NewGuid();
        var idempotencyKey = "INTAKE-ATHLETE-2026-XYZ";

        var receipt = new PartyPersonCreateReceipt
        {
            TenantId = tenantId,
            KeyHash = "SOME-HASH",
            RequestHash = "SOME-REQ-HASH",
            PartyId = existingPartyId,
        };

        _receipts
            .FindAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(receipt);

        var result = await _sut.GetOrCreatePersonPartyAsync(
            tenantId,
            "New Athlete",
            "New",
            "Athlete",
            null,
            false,
            idempotencyKey: idempotencyKey
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingPartyId);

        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_ValidParties_CreatesAndReturnsRelationship()
    {
        var tenantId = Guid.NewGuid();
        var guardianId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        _parties
            .GetByIdAsync(guardianId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = guardianId, TenantId = tenantId });

        _parties
            .GetByIdAsync(childId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = childId, TenantId = tenantId });

        _relationships
            .GetPagedAsync(tenantId, 1, 100, null, guardianId, Arg.Any<CancellationToken>())
            .Returns((new List<PartyRelationship>(), 0));

        var result = await _sut.EnsureGuardianRelationshipAsync(tenantId, guardianId, childId);

        result.IsSuccess.Should().BeTrue();
        result.Value.GuardianPartyId.Should().Be(guardianId);
        result.Value.ChildPartyId.Should().Be(childId);
        result.Value.RelationshipType.Should().Be("Guardian");

        await _relationships
            .Received(1)
            .AddAsync(
                Arg.Is<PartyRelationship>(r =>
                    r.TenantId == tenantId
                    && r.SourcePartyId == guardianId
                    && r.TargetPartyId == childId
                    && r.RelationshipType == PartyRelationshipType.Guardian
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_IdenticalGuardianAndChild_FailsValidation()
    {
        var tenantId = Guid.NewGuid();
        var samePartyId = Guid.NewGuid();

        // Attempting to link person to themselves as guardian
        var result = await _sut.EnsureGuardianRelationshipAsync(tenantId, samePartyId, samePartyId);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidRelationship");
        await _relationships
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyRelationship>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_MissingGuardian_FailsWithGuardianNotFound()
    {
        var tenantId = Guid.NewGuid();
        var missingGuardianId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        _parties
            .GetByIdAsync(missingGuardianId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);

        var result = await _sut.EnsureGuardianRelationshipAsync(
            tenantId,
            missingGuardianId,
            childId
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("GuardianNotFound");
    }
}
