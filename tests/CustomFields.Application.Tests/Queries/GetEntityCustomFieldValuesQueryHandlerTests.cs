using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

public sealed class GetEntityCustomFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence = Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetEntityCustomFieldValuesQueryHandler _handler;

    public GetEntityCustomFieldValuesQueryHandlerTests()
    {
        _handler = new GetEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityTypes, _existence, _currentUser, _idEncryption, _l);
    }

    private static EntityTypeItem PartyPersonType() =>
        new("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("bogus.type", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnDefinitionsOnly_WhenOwnerIdIsNull()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Key.Should().Be("shirt_size");
        result.Value[0].Value.Should().BeNull();
        await _values.DidNotReceive().GetByOwnerAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerIdIsMalformed()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "not-a-real-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerRecordDoesNotExistInCallerTenant()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldMergeStoredValue_WhenOwnerRecordExists()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldPreferTenantScopedValue_WhenBothGlobalAndTenantScopedRowsExistForSameField()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        // Both a global (TenantId == null) row and a tenant-scoped row exist for the
        // same CustomFieldId. This is legal: the unique index is on (TenantId,
        // EntityTypeKey, OwnerEntityId, CustomFieldId) and a NULL TenantId doesn't
        // collide with a non-null one, and the global tenant filter
        // (TenantId == null || TenantId == CurrentTenantId) makes both rows visible
        // to this tenant-scoped caller. A bare .ToDictionary(v => v.CustomFieldId)
        // would throw ArgumentException the moment both rows are read together.
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, TenantId = null, ValueText = "GLOBAL-DEFAULT" },
                new() { CustomFieldId = fieldId, TenantId = tenantId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WithoutCheckingExistence_WhenPermissionDeniedEvenWithOwnerId()
    {
        var ownerId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _existence.DidNotReceive().ExistsAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
