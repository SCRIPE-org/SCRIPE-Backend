using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.PersonProfile;

public sealed class CreatePersonProfileCommandHandlerTests
{
    private readonly IPersonProfileRepository _repository =
        Substitute.For<IPersonProfileRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreatePersonProfileCommandHandler _handler;

    public CreatePersonProfileCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        // Default: any queried contact resolves as a valid, same-tenant, Type=Person contact
        // (matching the PersonProfile/Person type invariant) so existing happy-path tests below
        // (which use inline Guid.NewGuid() ids) keep passing. ContactIdExistsAsync is left
        // unconfigured, which NSubstitute resolves to false (no conflict) by default.
        _contactRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Contact
            {
                Id = callInfo.Arg<Guid>(),
                TenantId = _currentUser.TenantId,
                Type = ContactType.Person,
            });
        _handler = new CreatePersonProfileCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnInternalId_WhenEntityIsCreatedSuccessfully()
    {
        var generatedId = Guid.NewGuid();
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => entity.Id = generatedId),
            Arg.Any<CancellationToken>()
        );
        var command = new CreatePersonProfileCommand(
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(generatedId);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var command = new CreatePersonProfileCommand(
            Guid.NewGuid(),
            "Mariam",
            "Saleh",
            new DateTime(1995, 11, 20),
            false
        );
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactDoesNotExist()
    {
        // Recovery: ContactId was previously assigned with zero existence/tenant check.
        var contactId = Guid.NewGuid();
        var command = new CreatePersonProfileCommand(
            contactId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactBelongsToAnotherTenant()
    {
        // A cross-tenant contact is invisible to the tenant-scoped repository query, so it
        // surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var contactId = Guid.NewGuid();
        var command = new CreatePersonProfileCommand(
            contactId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenContactTypeIsNotPerson()
    {
        // Gap: nothing previously stopped a Type=Organization contact from acquiring a
        // PersonProfile row, even though ContactType models the two as mutually exclusive.
        var contactId = Guid.NewGuid();
        var tenantId = _currentUser.TenantId;
        var command = new CreatePersonProfileCommand(
            contactId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenantId,
                    Type = ContactType.Organization,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenContactAlreadyHasAPersonRecord()
    {
        // Gap: a second Create for the same ContactId previously reached SaveChanges and threw
        // an unhandled DbUpdateException against the DB's unique index on ContactId.
        var contactId = Guid.NewGuid();
        var tenantId = _currentUser.TenantId.GetValueOrDefault();
        var command = new CreatePersonProfileCommand(
            contactId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _repository
            .ContactIdExistsAsync(contactId, tenantId, null, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext()
    {
        // P0 fix: a null TenantId (e.g. a platform Super User with no tenant context) must
        // never reach entity construction — BaseDbContext's global tenant query filter treats a
        // NULL TenantId row as visible to every tenant, turning a missing guard into a live
        // cross-tenant leak.
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new CreatePersonProfileCommand(
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactHasNoTenantOwner()
    {
        var contactId = Guid.NewGuid();
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = null,
                    Type = ContactType.Person,
                }
            );

        var result = await _handler.Handle(
            new CreatePersonProfileCommand(contactId, "Yusuf", "Karim", null, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectEmptyTenantContext()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var result = await _handler.Handle(
            new CreatePersonProfileCommand(Guid.NewGuid(), "Yusuf", "Karim", null, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
