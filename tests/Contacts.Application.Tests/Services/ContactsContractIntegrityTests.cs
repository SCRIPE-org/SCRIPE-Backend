using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Contacts.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Application.Common;
using NSubstitute;

namespace Contacts.Application.Tests.Services;

public class ContactsContractIntegrityTests
{
    private readonly IContactRepository _contacts = Substitute.For<IContactRepository>();
    private readonly IPersonProfileRepository _people = Substitute.For<IPersonProfileRepository>();
    private readonly IContactRelationshipRepository _relationships =
        Substitute.For<IContactRelationshipRepository>();
    private readonly IContactPointRepository _contactPoints =
        Substitute.For<IContactPointRepository>();
    private readonly IPersonProfileCreateReceiptRepository _receipts =
        Substitute.For<IPersonProfileCreateReceiptRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();

    private readonly ContactsContract _sut;

    public ContactsContractIntegrityTests()
    {
        _sut = new ContactsContract(
            _contacts,
            _people,
            _relationships,
            _contactPoints,
            _receipts,
            _unitOfWork
        );
    }

    [Fact]
    public async Task GetOrCreatePersonContact_SearchBeforeCreate_FindsExistingPersonByPhone()
    {
        var tenantId = Guid.NewGuid();
        var existingContactId = Guid.NewGuid();
        var phone = "+966501112233";

        var matchingContact = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = existingContactId,
            Type = ContactPointType.Phone,
            Value = phone,
        };

        _contactPoints
            .GetPagedAsync(1, 20, phone, Arg.Any<CancellationToken>())
            .Returns((new List<ContactPoint> { matchingContact }, 1));

        var result = await _sut.GetOrCreatePersonContactAsync(
            tenantId,
            "Omar Al-Mansoor",
            "Omar",
            "Al-Mansoor",
            null,
            false,
            phone: phone
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingContactId);

        // Verify no duplicate contact was created
        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _people
            .DidNotReceive()
            .AddAsync(Arg.Any<PersonProfile>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrCreatePersonContact_SearchBeforeCreate_FindsExistingPersonByNameAndBirthDate()
    {
        var tenantId = Guid.NewGuid();
        var existingContactId = Guid.NewGuid();
        var dob = new DateOnly(2014, 5, 20);

        var existingPerson = new PersonProfile
        {
            TenantId = tenantId,
            ContactId = existingContactId,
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
            .Returns((new List<PersonProfile> { existingPerson }, 1));

        var result = await _sut.GetOrCreatePersonContactAsync(
            tenantId,
            "Tariq Aziz",
            "Tariq",
            "Aziz",
            dob,
            isMinor: true
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingContactId);

        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrCreatePersonContact_IdempotentRetryWithKey_ReturnsExistingContactFromReceipt()
    {
        var tenantId = Guid.NewGuid();
        var existingContactId = Guid.NewGuid();
        var idempotencyKey = "INTAKE-ATHLETE-2026-XYZ";

        var receipt = new PersonProfileCreateReceipt
        {
            TenantId = tenantId,
            KeyHash = "SOME-HASH",
            RequestHash = "SOME-REQ-HASH",
            ContactId = existingContactId,
        };

        _receipts
            .FindAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(receipt);

        var result = await _sut.GetOrCreatePersonContactAsync(
            tenantId,
            "New Athlete",
            "New",
            "Athlete",
            null,
            false,
            idempotencyKey: idempotencyKey
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existingContactId);

        await _contacts.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_ValidContacts_CreatesAndReturnsRelationship()
    {
        var tenantId = Guid.NewGuid();
        var guardianId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        _contacts
            .GetByIdAsync(guardianId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = guardianId, TenantId = tenantId });

        _contacts
            .GetByIdAsync(childId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = childId, TenantId = tenantId });

        _relationships
            .GetPagedAsync(tenantId, 1, 100, null, guardianId, Arg.Any<CancellationToken>())
            .Returns((new List<ContactRelationship>(), 0));

        var result = await _sut.EnsureGuardianRelationshipAsync(tenantId, guardianId, childId);

        result.IsSuccess.Should().BeTrue();
        result.Value.GuardianContactId.Should().Be(guardianId);
        result.Value.ChildContactId.Should().Be(childId);
        result.Value.RelationshipType.Should().Be("Guardian");

        await _relationships
            .Received(1)
            .AddAsync(
                Arg.Is<ContactRelationship>(r =>
                    r.TenantId == tenantId
                    && r.SourceContactId == guardianId
                    && r.TargetContactId == childId
                    && r.RelationshipType == ContactRelationshipType.Guardian
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_IdenticalGuardianAndChild_FailsValidation()
    {
        var tenantId = Guid.NewGuid();
        var sameContactId = Guid.NewGuid();

        // Attempting to link person to themselves as guardian
        var result = await _sut.EnsureGuardianRelationshipAsync(tenantId, sameContactId, sameContactId);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidRelationship");
        await _relationships
            .DidNotReceive()
            .AddAsync(Arg.Any<ContactRelationship>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureGuardianRelationship_MissingGuardian_FailsWithGuardianNotFound()
    {
        var tenantId = Guid.NewGuid();
        var missingGuardianId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        _contacts
            .GetByIdAsync(missingGuardianId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);

        var result = await _sut.EnsureGuardianRelationshipAsync(
            tenantId,
            missingGuardianId,
            childId
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("GuardianNotFound");
    }
}
