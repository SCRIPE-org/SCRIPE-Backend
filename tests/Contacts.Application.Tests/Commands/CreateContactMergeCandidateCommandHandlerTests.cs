using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Tests.Commands;

using Entity = Contacts.Domain.Entities.ContactMergeCandidate;

public sealed class CreateMergeCandidateCommandHandlerTests
{
    private readonly IMergeCandidateRepository _repository =
        Substitute.For<IMergeCandidateRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateMergeCandidateCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public CreateMergeCandidateCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        _currentUser.TenantId.Returns(_tenantId);
        // Default: any queried contact resolves as a valid, same-tenant contact so existing
        // happy-path tests below (which use inline Guid.NewGuid() ids) keep passing.
        _contactRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Contact { Id = callInfo.Arg<Guid>(), TenantId = _tenantId });
        _handler = new CreateMergeCandidateCommandHandler(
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
        Entity? captured = null;
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => captured = entity),
            Arg.Any<CancellationToken>()
        );
        var command = new CreateMergeCandidateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
        result.Value.Should().Be(captured!.Id);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = primaryContactId, TenantId = tenantId });
        _contactRepository
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = duplicateContactId, TenantId = tenantId });
        var command = new CreateMergeCandidateCommand(
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Confirmed,
            92.1m,
            "Identical email and national ID"
        );
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPrimaryContactDoesNotExist()
    {
        // Recovery: PrimaryContactId/DuplicateContactId were previously assigned with
        // zero existence/tenant check.
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var command = new CreateMergeCandidateCommand(
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPrimaryContactBelongsToAnotherTenant()
    {
        // A cross-tenant primary contact is invisible to the tenant-scoped repository query, so
        // it surfaces identically to a nonexistent id: GetByIdAsync returns null. Duplicate
        // side resolves via the constructor default (valid), proving primary-side rejection
        // is independent of the duplicate side.
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var command = new CreateMergeCandidateCommand(
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDuplicateContactDoesNotExist()
    {
        // Primary side resolves via the constructor default (valid), proving the rejection is
        // caused specifically by the duplicate contact check, independent of the primary side.
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var command = new CreateMergeCandidateCommand(
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );
        _contactRepository
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDuplicateContactBelongsToAnotherTenant()
    {
        // A cross-tenant duplicate contact is invisible to the tenant-scoped repository query,
        // so it surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var command = new CreateMergeCandidateCommand(
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );
        _contactRepository
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectContactReference_WhenRepositoryReturnsDifferentTenantRow()
    {
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = primaryContactId, TenantId = Guid.NewGuid() });
        _contactRepository
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = duplicateContactId, TenantId = _tenantId });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new CreateMergeCandidateCommand(
                primaryContactId,
                duplicateContactId,
                MergeCandidateStatus.Pending,
                50m,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPrimaryAndDuplicateAreTheSameContact()
    {
        // Gap: nothing previously stopped a contact from being recorded as its own merge
        // duplicate.
        var contactId = Guid.NewGuid();
        var command = new CreateMergeCandidateCommand(
            contactId,
            contactId,
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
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
        var command = new CreateMergeCandidateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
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
        var command = new CreateMergeCandidateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            87.4m,
            "Matching phone and DOB"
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
