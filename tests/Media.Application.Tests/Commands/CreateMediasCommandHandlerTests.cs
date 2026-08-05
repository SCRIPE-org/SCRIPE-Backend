using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using Media.Application.Commands;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using Media.Application.Abstractions;

namespace Media.Application.Tests.Commands;

using Entity = Media.Domain.Entities.Medias;

public sealed class CreateMediasCommandHandlerTests
{
    private readonly IMediasRepository _repository = Substitute.For<IMediasRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMediaUnitOfWork _unitOfWork = Substitute.For<IMediaUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateMediasCommandHandler _handler;

    public CreateMediasCommandHandlerTests()
    {
        _handler = new CreateMediasCommandHandler(_repository, _idEncryption, _unitOfWork, _currentUser, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var command = new CreateMediasCommand("Test Name", "Test Description");
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");

        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Gap: Medias had no TenantId at all -- a fully live, permissioned CRUD
    /// surface with no tenant scoping (GetMedias returned every tenant's rows in
    /// one shared list, NameExistsAsync enforced uniqueness globally). Fixed by
    /// adding Medias.TenantId (a Guid?/Guid? property, so BaseDbContext's ambient
    /// tenant filter picks it up automatically) and stamping it here from the
    /// caller's own current-user context, the same way CreateCustomFieldCommandHandler
    /// does for CustomField.TenantId.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldStampCallersTenantId_OnTheCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var command = new CreateMediasCommand("Test Name", "Test Description");
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(false);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(command, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenNameAlreadyExists()
    {
        // Arrange
        var command = new CreateMediasCommand("Duplicate Name", "Test Description");
        _repository.NameExistsAsync(command.Name, null, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);

        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
