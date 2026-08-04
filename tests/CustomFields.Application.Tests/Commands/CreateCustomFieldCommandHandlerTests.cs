using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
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
    public async Task Handle_ShouldReturnConflict_WhenConcurrentCreateRacesPastThePreCheck()
    {
        // The KeyExistsAsync pre-check is TOCTOU-vulnerable under real concurrency: two
        // requests for the same (tenant, entityType, key) can both see "doesn't exist yet",
        // then race on SaveChangesAsync. The loser's DB-level unique-constraint violation
        // (CustomFieldConfiguration.cs: HasIndex(TenantId, EntityTypeKey, Key).IsUnique())
        // surfaces as a DbUpdateException, which CreateCustomFieldCommand handlers must catch
        // and translate -- DomainExceptionHandler<TRequest,TResponse,TException> (fixed to
        // apply to commands as well as queries, see Core.Application/Behaviors/
        // DomainExceptionHandler.cs) only recognizes InvalidOperationException,
        // UnauthorizedAccessException, KeyNotFoundException, and ArgumentException.
        // DbUpdateException is not in that list, so an uncaught one here still falls straight
        // through to GlobalExceptionMiddleware's uncontrolled-500 default arm.
        _entityTypes.IsRegistered("party.person").Returns(true);
        _repository.KeyExistsAsync("party.person", "shirt_size", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var uniqueViolation = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception("SQLite Error 19: 'UNIQUE constraint failed: CustomFields.TenantId, CustomFields.EntityTypeKey, CustomFields.Key'."));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(uniqueViolation);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task Handle_ShouldNotSwallowUnrelatedDbUpdateExceptions()
    {
        // Only a genuine uniqueness violation should be translated to Conflict -- any other
        // DbUpdateException (e.g. a real connectivity/constraint failure unrelated to the
        // (tenant, entityType, key) uniqueness rule) must still propagate, not be silently
        // mapped to the wrong error.
        _entityTypes.IsRegistered("party.person").Returns(true);
        _repository.KeyExistsAsync("party.person", "shirt_size", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var unrelatedFailure = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception("A network-related or instance-specific error occurred while establishing a connection to SQL Server."));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(unrelatedFailure);

        var act = async () => await _handler.Handle(ValidCommand(), CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateException>();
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
