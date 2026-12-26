using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

public sealed class CreateFieldGroupCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateFieldGroupCommandHandler _handler;

    public CreateFieldGroupCommandHandlerTests()
    {
        _handler = new CreateFieldGroupCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _entityTypes,
            _currentUser,
            _l
        );
    }

    private static CreateFieldGroupCommand ValidCommand(
        bool isGlobal = false,
        string stableKey = "contact_details"
    ) => new("contacts.person", stableKey, "Contact Details", "تفاصيل الاتصال", 0, isGlobal);

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_AndStampCurrentTenant_WhenCreatedSuccessfully()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        // Fix round 1 (T-4): Encrypt is stubbed for a SPECIFIC guid, not Arg.Any -- an
        // unconfigured NSubstitute call (e.g. the handler encrypting some other/default
        // guid) now returns null instead of the same fixed string every guid would have
        // produced, so result.Value.Should().Be(...) below actually pins which id was
        // encrypted, not merely that encryption happened at all.
        Guid? encryptedGuidArg = null;
        _idEncryption.Encrypt(Arg.Do<Guid>(g => encryptedGuidArg = g)).Returns("encrypted-id");

        FieldGroup? captured = null;
        await _repository.AddAsync(
            Arg.Do<FieldGroup>(g => captured = g),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.LabelEn.Should().Be("Contact Details");
        encryptedGuidArg
            .Should()
            .Be(captured.Id, "the returned id must be the CREATED entity's own id");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNonSuperAdminRequestsGlobal()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _repository
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateGlobalGroup_WhenSuperAdminRequestsGlobal()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.IsSuperAdmin.Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        FieldGroup? captured = null;
        await _repository.AddAsync(
            Arg.Do<FieldGroup>(g => captured = g),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().BeNull();
    }

    // -- Wave 6 row 6.5: the stable-key uniqueness guard -----------------------------------------

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheStableKeyIsAlreadyTaken()
    {
        // THE APPLICATION-LEVEL GUARD, and for platform-global groups it is the ONLY one. TenantId is
        // nullable, so the unique index on (TenantId, EntityTypeKey, StableKey) is auto-filtered to
        // non-null on SqlServer and Oracle and NULL-distinct on PostgreSql -- two platform groups
        // could otherwise share a key on every provider without the database objecting, and a schema
        // export would then contain two rows claiming the same identity.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .StableKeyExistsAsync(
                "contacts.person",
                "contact_details",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _repository
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCheckUniquenessAgainstTheRequestedKey_NotAHardcodedOne()
    {
        // Pins that the guard actually passes the caller's key through. A guard that always checked
        // the same literal would pass this file's happy-path tests and protect nothing.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        await _handler.Handle(ValidCommand(stableKey: "compliance"), CancellationToken.None);

        await _repository
            .Received(1)
            .StableKeyExistsAsync("contacts.person", "compliance", null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPersistTheStableKey()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        await _handler.Handle(ValidCommand(stableKey: "compliance"), CancellationToken.None);

        var captured = (FieldGroup)
            _repository
                .ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(IFieldGroupRepository.AddAsync))
                .Select(c => c.GetArguments()[0]!)
                .Single();

        captured.StableKey.Should().Be("compliance");
    }
}
