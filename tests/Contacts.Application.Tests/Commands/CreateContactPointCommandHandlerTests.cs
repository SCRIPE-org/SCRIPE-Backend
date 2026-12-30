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

using Entity = Contacts.Domain.Entities.ContactPoint;

public sealed class CreateContactPointCommandHandlerTests
{
    private readonly IContactPointRepository _repository =
        Substitute.For<IContactPointRepository>();
    private readonly IContactPointCreateReceiptRepository _receipts =
        Substitute.For<IContactPointCreateReceiptRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateContactPointCommandHandler _handler;

    public CreateContactPointCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        var defaultTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(defaultTenantId);
        // Default: any queried contact resolves as a valid, same-tenant contact so existing
        // happy-path tests below (which use inline Guid.NewGuid() ids) keep passing.
        _contactRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Contact
            {
                Id = callInfo.Arg<Guid>(),
                TenantId = _currentUser.TenantId,
            });
        _handler = new CreateContactPointCommandHandler(
            _repository,
            _receipts,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnInternalId_WhenEntityIsCreatedSuccessfully()
    {
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
            true
        );
        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBe(Guid.Empty);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Phone,
            "+20 100 234 5678",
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
        var command = new CreateContactPointCommand(
            contactId,
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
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
    public async Task Handle_ShouldReturnNotFound_WhenContactIsInactive()
    {
        var contactId = Guid.NewGuid();
        var command = new CreateContactPointCommand(
            contactId,
            ContactPointType.Email,
            "layla@example.test",
            true
        );
        _contactRepository
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = contactId, IsActive = false });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReplayExistingReceipt_ForSameTenantAndRequest()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var contactPointId = Guid.NewGuid();
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla@example.test",
            true,
            "stable-key"
        );
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new ContactPointCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = command.RequestHash,
                    ContactPointId = contactPointId,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(contactPointId);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldConflict_WhenIdempotencyKeyIsReusedForDifferentRequest()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "new@example.test",
            true,
            "stable-key"
        );
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new ContactPointCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = "different-request-hash",
                    ContactPointId = Guid.NewGuid(),
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPersistReceiptWithContactPoint_InOneSave()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Phone,
            "+201001234567",
            true,
            "stable-key"
        );
        Entity? addedContactPoint = null;
        ContactPointCreateReceipt? addedReceipt = null;
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => addedContactPoint = entity),
            Arg.Any<CancellationToken>()
        );
        await _receipts.AddAsync(
            Arg.Do<ContactPointCreateReceipt>(receipt => addedReceipt = receipt),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(addedContactPoint!.Id);
        addedContactPoint.Should().NotBeNull();
        addedReceipt.Should().NotBeNull();
        addedReceipt!.TenantId.Should().Be(tenantId);
        addedReceipt.KeyHash.Should().Be(command.KeyHash);
        addedReceipt.RequestHash.Should().Be(command.RequestHash);
        addedReceipt.ContactPointId.Should().Be(addedContactPoint!.Id);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReplayConcurrentWinner_WhenReceiptUniqueConstraintRaces()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla@example.test",
            true,
            "stable-key"
        );
        var contactPointId = Guid.NewGuid();
        var winner = new ContactPointCreateReceipt
        {
            TenantId = tenantId,
            KeyHash = command.KeyHash!,
            RequestHash = command.RequestHash,
            ContactPointId = contactPointId,
        };
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<ContactPointCreateReceipt?>(null),
                Task.FromResult<ContactPointCreateReceipt?>(winner)
            );
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ =>
                throw new Microsoft.EntityFrameworkCore.DbUpdateException("unique receipt race")
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(contactPointId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenContactBelongsToAnotherTenant()
    {
        // A cross-tenant contact is invisible to the tenant-scoped repository query, so it
        // surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var contactId = Guid.NewGuid();
        var command = new CreateContactPointCommand(
            contactId,
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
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
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext()
    {
        // P0 fix: a null TenantId (e.g. a platform Super User with no tenant context) must
        // never reach entity construction — BaseDbContext's global tenant query filter treats a
        // NULL TenantId row as visible to every tenant, turning a missing guard into a live
        // cross-tenant leak.
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla.haddad@sahara-sports.eg",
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
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserTenantIsEmpty()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var command = new CreateContactPointCommand(
            Guid.NewGuid(),
            ContactPointType.Email,
            "layla@example.test",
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
}
