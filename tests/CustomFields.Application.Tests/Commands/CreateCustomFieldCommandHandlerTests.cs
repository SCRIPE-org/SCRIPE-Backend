using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Commands;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Application.Abstractions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class CreateCustomFieldCommandHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateCustomFieldCommandHandler _handler;

    public CreateCustomFieldCommandHandlerTests()
    {
        _featureChecker.IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);

        _handler = new CreateCustomFieldCommandHandler(
            _repository, _idEncryption, _unitOfWork, _entityTypes, _currentUser, _l, _featureChecker);
    }

    private static CreateCustomFieldCommand ValidCommand(
        CustomFieldValueType type = CustomFieldValueType.Text, string? options = null) =>
        new("party.person", "shirt_size", "Shirt Size", "مقاس القميص", type, false, options, 0);

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenCreatedSuccessfully()
    {
        var command = ValidCommand();
        _entityTypes.IsRegistered("party.person").Returns(true);
        _repository.KeyExistsAsync("party.person", "shirt_size", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("party.person").Returns(true);
        _repository.KeyExistsAsync("party.person", "shirt_size", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.IsRegistered("party.person").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenKeyAlreadyExists()
    {
        _entityTypes.IsRegistered("party.person").Returns(true);
        _repository.KeyExistsAsync("party.person", "shirt_size", null, Arg.Any<CancellationToken>()).Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenSelectFieldHasNoOptions()
    {
        _entityTypes.IsRegistered("party.person").Returns(true);

        var result = await _handler.Handle(
            ValidCommand(CustomFieldValueType.Select, options: null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenNonSelectFieldHasOptions()
    {
        _entityTypes.IsRegistered("party.person").Returns(true);

        var result = await _handler.Handle(
            ValidCommand(CustomFieldValueType.Text, options: "a\nb"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
