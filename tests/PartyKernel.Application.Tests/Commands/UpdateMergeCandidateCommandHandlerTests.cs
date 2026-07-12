using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.MergeCandidate;

public sealed class UpdateMergeCandidateCommandHandlerTests
{
    private readonly IMergeCandidateRepository _repository = Substitute.For<IMergeCandidateRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateMergeCandidateCommandHandler _handler;

    public UpdateMergeCandidateCommandHandlerTests()
    {
        _handler = new UpdateMergeCandidateCommandHandler(_repository, _idEncryption, _unitOfWork, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsUpdatedSuccessfully()
    {
        var primaryPartyId = Guid.NewGuid();
        var duplicatePartyId = Guid.NewGuid();
        var command = new UpdateMergeCandidateCommand("encrypted-id", primaryPartyId, duplicatePartyId, MergeCandidateStatus.Confirmed, 95.5m, "Confirmed by data steward");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            PrimaryPartyId = Guid.NewGuid(),
            DuplicatePartyId = Guid.NewGuid(),
            Status = MergeCandidateStatus.Pending,
            MatchScore = 70.0m,
            Reason = "Matching surname"
        };

        _idEncryption.Decrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);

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
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        var command = new UpdateMergeCandidateCommand("invalid-id", Guid.NewGuid(), Guid.NewGuid(), MergeCandidateStatus.Rejected, 40.0m, "Rejected on review");
        _idEncryption.Decrypt(command.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdateMergeCandidateCommand("encrypted-id", Guid.NewGuid(), Guid.NewGuid(), MergeCandidateStatus.Merged, 99.0m, "Merged into primary record");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.Decrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
