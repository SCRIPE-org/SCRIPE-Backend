using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.MergeCandidate;

public sealed class UpdateMergeCandidateCommandHandlerTests
{
    private readonly IMergeCandidateRepository _repository =
        Substitute.For<IMergeCandidateRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UpdateMergeCandidateCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public UpdateMergeCandidateCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _handler = new UpdateMergeCandidateCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var primaryPartyId = Guid.NewGuid();
        var duplicatePartyId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            primaryPartyId,
            duplicatePartyId,
            MergeCandidateStatus.Confirmed,
            95.5m,
            "Confirmed by data steward"
        );
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            PrimaryPartyId = Guid.NewGuid(),
            DuplicatePartyId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
            MatchScore = 70.0m,
            Reason = "Matching surname",
        };

        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _partyRepository
            .GetByIdAsync(primaryPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = primaryPartyId, TenantId = _tenantId });
        _partyRepository
            .GetByIdAsync(duplicatePartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = duplicatePartyId, TenantId = _tenantId });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.PrimaryPartyId.Should().Be(command.PrimaryPartyId);
        existingEntity.DuplicatePartyId.Should().Be(command.DuplicatePartyId);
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
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotUpdate_WhenPartyReferenceBelongsToAnotherTenant()
    {
        var id = Guid.NewGuid();
        var primaryPartyId = Guid.NewGuid();
        var duplicatePartyId = Guid.NewGuid();
        var candidate = new Entity { Id = id, TenantId = _tenantId };
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(candidate);
        _partyRepository
            .GetByIdAsync(primaryPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = primaryPartyId, TenantId = Guid.NewGuid() });
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(
            new UpdateMergeCandidateCommand(
                id,
                primaryPartyId,
                duplicatePartyId,
                MergeCandidateStatus.Confirmed,
                90m,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(duplicatePartyId, Arg.Any<CancellationToken>());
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
    public async Task Handle_ShouldReturnNotFound_WhenPrimaryPartyDoesNotExist()
    {
        // Arrange -- recovery: PrimaryPartyId/DuplicatePartyId were previously assigned with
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
        _partyRepository
            .GetByIdAsync(command.PrimaryPartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDuplicatePartyDoesNotExist()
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
        _partyRepository
            .GetByIdAsync(command.PrimaryPartyId, Arg.Any<CancellationToken>())
            .Returns(new Party { Id = command.PrimaryPartyId, TenantId = _tenantId });
        _partyRepository
            .GetByIdAsync(command.DuplicatePartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPrimaryAndDuplicateAreTheSameParty()
    {
        // Gap: nothing previously stopped a party from being recorded as its own merge
        // duplicate.
        var partyId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand(
            decryptedGuid,
            partyId,
            partyId,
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
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
