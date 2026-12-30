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

public sealed class UpdateMergeCandidateCommandHandlerTests
{
    private readonly IMergeCandidateRepository _repository =
        Substitute.For<IMergeCandidateRepository>();
    private readonly IContactRepository _contactRepository = Substitute.For<IContactRepository>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateMergeCandidateCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateMergeCandidateCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdateMergeCandidateCommandHandler(
            _repository,
            _contactRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            primaryContactId,
            duplicateContactId,
            MergeCandidateStatus.Confirmed,
            95.5m,
            "Confirmed by data steward"
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            PrimaryContactId = Guid.NewGuid(),
            DuplicateContactId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
            MatchScore = 70.0m,
            Reason = "Matching surname",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = primaryContactId, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = duplicateContactId, TenantId = _tenantId });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PrimaryContactId.Should().Be(command.PrimaryContactId);
        existingEntity.DuplicateContactId.Should().Be(command.DuplicateContactId);
        existingEntity.Status.Should().Be(command.Status);
        existingEntity.MatchScore.Should().Be(command.MatchScore);
        existingEntity.Reason.Should().Be(command.Reason);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectBeforeRepositoryAccess_WhenTenantContextIsMissing()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new UpdateMergeCandidateCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                MergeCandidateStatus.Pending,
                50m,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _repository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotUpdate_WhenCandidateBelongsToAnotherTenant()
    {
        var id = Guid.NewGuid();
        _repository
            .GetByIdAsync(id, Arg.Any<CancellationToken>())
            .Returns(new Entity { Id = id, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdateMergeCandidateCommand(
                id,
                Guid.NewGuid(),
                Guid.NewGuid(),
                MergeCandidateStatus.Confirmed,
                90m,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotUpdate_WhenContactReferenceBelongsToAnotherTenant()
    {
        var id = Guid.NewGuid();
        var primaryContactId = Guid.NewGuid();
        var duplicateContactId = Guid.NewGuid();
        var candidate = new Entity { Id = id, TenantId = _tenantId };
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(candidate);
        _contactRepository
            .GetByIdAsync(primaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = primaryContactId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdateMergeCandidateCommand(
                id,
                primaryContactId,
                duplicateContactId,
                MergeCandidateStatus.Confirmed,
                90m,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(duplicateContactId, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdateMergeCandidateCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Rejected,
            40.0m,
            "Rejected on review"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Merged,
            99.0m,
            "Merged into primary record"
        );

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPrimaryContactDoesNotExist()
    {
        // Arrange -- recovery: PrimaryContactId/DuplicateContactId were previously assigned with
        // zero existence/tenant check.
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            50.0m,
            null
        );
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.PrimaryContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDuplicateContactDoesNotExist()
    {
        // Arrange
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            50.0m,
            null
        );
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _contactRepository
            .GetByIdAsync(command.PrimaryContactId, Arg.Any<CancellationToken>())
            .Returns(new Contact { Id = command.PrimaryContactId, TenantId = _tenantId });
        _contactRepository
            .GetByIdAsync(command.DuplicateContactId, Arg.Any<CancellationToken>())
            .Returns((Contact?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPrimaryAndDuplicateAreTheSameContact()
    {
        // Gap: nothing previously stopped a contact from being recorded as its own merge
        // duplicate.
        var contactId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            contactId,
            contactId,
            MergeCandidateStatus.Confirmed,
            95.5m,
            "Confirmed by data steward"
        );
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _contactRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
