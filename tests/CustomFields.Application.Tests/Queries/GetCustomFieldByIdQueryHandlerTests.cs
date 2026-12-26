using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class GetCustomFieldByIdQueryHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICustomFieldScopePolicy _scopePolicy =
        Substitute.For<ICustomFieldScopePolicy>();
    private readonly GetCustomFieldByIdQueryHandler _handler;

    public GetCustomFieldByIdQueryHandlerTests()
    {
        _scopePolicy
            .ResolveExistingScope(Arg.Any<Entity>())
            .Returns(
                new CustomFieldScopeDecision(CustomFieldScope.Tenant, null, false, false, false)
            );
        _handler = new GetCustomFieldByIdQueryHandler(
            _repository,
            _fieldDefinitions,
            _idEncryption,
            _mapper,
            _l,
            _scopePolicy
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetCustomFieldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var expectedResponse = new CustomFieldResponse(
            query.Id,
            "contacts.person",
            "shirt_size",
            "Shirt Size",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            null,
            0,
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<CustomFieldResponse>(existingEntity).Returns(expectedResponse);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetCustomFieldByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldPatchInEncryptedFieldGroupId_WhenTwinHasAGroup()
    {
        // Wave 5 row 5.2: FieldGroupId lives on the FieldDefinition twin, not
        // CustomField -- proves the supplemental twin lookup actually reaches the
        // response. Without this, an edit form round-tripping UpdateCustomFieldCommand's
        // full-replace semantics would silently clear every field's group on its next
        // unrelated edit.
        var query = new GetCustomFieldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var twin = new FieldDefinition { Id = decryptedGuid, FieldGroupId = groupId };
        var mappedResponse = new CustomFieldResponse(
            query.Id,
            "contacts.person",
            "shirt_size",
            "Shirt Size",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            null,
            0,
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<CustomFieldResponse>(existingEntity).Returns(mappedResponse);
        _fieldDefinitions.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(twin);
        _idEncryption.Encrypt(groupId).Returns("encrypted-group-id");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.FieldGroupId.Should().Be("encrypted-group-id");
    }

    [Fact]
    public async Task Handle_ShouldLeaveFieldGroupIdNull_WhenTwinIsUngrouped()
    {
        // Fix round 1 (T-2): the mapped response already defaults FieldGroupId to null, so
        // asserting only that would stay green even if the entire supplemental-twin block
        // were deleted. Two extra assertions disambiguate "the block ran and correctly did
        // nothing" from "the block does not exist": the twin lookup itself must have run
        // (Received), and Encrypt must never be called for a null FieldGroupId
        // (DidNotReceive) -- a broken implementation that skipped the `is { } groupId`
        // guard and encrypted a default/empty guid unconditionally would fail this.
        var query = new GetCustomFieldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var twin = new FieldDefinition { Id = decryptedGuid, FieldGroupId = null };
        var mappedResponse = new CustomFieldResponse(
            query.Id,
            "contacts.person",
            "shirt_size",
            "Shirt Size",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            null,
            0,
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<CustomFieldResponse>(existingEntity).Returns(mappedResponse);
        _fieldDefinitions.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(twin);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.FieldGroupId.Should().BeNull();
        await _fieldDefinitions
            .Received(1)
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>());
        _idEncryption.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_ShouldLeaveFieldGroupIdNull_WhenNoTwinExists()
    {
        // Fix round 1 (T-5): the handler's own comment calls out "a field that predates any
        // backfill (no twin yet)" as a supported case -- this pins it explicitly rather than
        // relying on an unconfigured NSubstitute default to happen to return null.
        var query = new GetCustomFieldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var mappedResponse = new CustomFieldResponse(
            query.Id,
            "contacts.person",
            "shirt_size",
            "Shirt Size",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            null,
            0,
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<CustomFieldResponse>(existingEntity).Returns(mappedResponse);
        _fieldDefinitions
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((FieldDefinition?)null);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.FieldGroupId.Should().BeNull();
        _idEncryption.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetCustomFieldByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
