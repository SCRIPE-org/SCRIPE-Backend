using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using WorkManagement.Application.Commands;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;
using WorkManagement.Application.Abstractions;

namespace WorkManagement.Application.Tests.Commands;

using Entity = WorkManagement.Domain.Entities.WorkItem;

public sealed class CreateWorkItemCommandHandlerTests
{
    private readonly IWorkItemRepository _repository = Substitute.For<IWorkItemRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IWorkManagementUnitOfWork _unitOfWork = Substitute.For<IWorkManagementUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateWorkItemCommandHandler _handler;

    public CreateWorkItemCommandHandlerTests()
    {
        _featureChecker.IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);

        _handler = new CreateWorkItemCommandHandler(
            _repository, _idEncryption, _unitOfWork, _entityTypes, _currentUser, _l, _featureChecker);
    }

    private static CreateWorkItemCommand ValidCommand(
        WorkItemStatus status = WorkItemStatus.Todo,
        string? ownerKey = null) =>
        new("Prepare training plan", "Draft the U12 plan", status,
            WorkItemPriority.Normal, null, ownerKey, ownerKey is null ? null : Guid.NewGuid(), null);

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenCreatedSuccessfully()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldStampCompletedAt_WhenCreatedTerminal()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(WorkItemStatus.Done), CancellationToken.None);

        captured!.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_ShouldValidateOwnerEntityTypeKey_AgainstRegistry()
    {
        _entityTypes.IsRegistered("party.person").Returns(false);

        var result = await _handler.Handle(
            ValidCommand(ownerKey: "party.person"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowRegisteredOwnerEntityTypeKey()
    {
        _entityTypes.IsRegistered("party.person").Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(
            ValidCommand(ownerKey: "party.person"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
