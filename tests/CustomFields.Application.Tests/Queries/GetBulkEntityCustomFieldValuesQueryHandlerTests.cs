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

public sealed class GetBulkEntityCustomFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence = Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetBulkEntityCustomFieldValuesQueryHandler _handler;

    public GetBulkEntityCustomFieldValuesQueryHandlerTests()
    {
        _handler = new GetBulkEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityTypes, _existence, _currentUser, _idEncryption, _l);
    }

    private static EntityTypeItem PartyPersonType() =>
        new("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("bogus.type", ["id1"]), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["id1"]), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenOwnerIdCountExceedsCap()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        var tooMany = Enumerable.Range(0, 101).Select(i => $"id-{i}").ToList();

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", tooMany), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReturnColumnsOnly_WhenOwnerIdsIsEmpty()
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
            new GetBulkEntityCustomFieldValuesQuery("party.person", []), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Should().ContainSingle();
        result.Value.Columns[0].Key.Should().Be("shirt_size");
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence.DidNotReceiveWithAnyArgs().ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenIdIsMalformed()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["not-a-real-id"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence.DidNotReceiveWithAnyArgs().ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenRecordDoesNotExistInCallerTenant()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(ownerId)),
                tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["encrypted-owner-id"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldKeyValuesByTheCallersOwnRequestIdString_AndMergeCorrectly()
    {
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, ValueText = "M" },
                // ownerId2 has no stored value -- must still appear in the response
                // with an empty cell, not be dropped from the dictionary entirely.
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().ContainKey("enc-1");
        result.Value.ValuesByOwnerId.Should().ContainKey("enc-2");
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("M");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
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
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId, CustomFieldId = fieldId, TenantId = null, ValueText = "GLOBAL-DEFAULT" },
                new() { OwnerEntityId = ownerId, CustomFieldId = fieldId, TenantId = tenantId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldCallExistenceCheckExactlyOnce_RegardlessOfOwnerCount()
    {
        // Regression guard for the N-concurrent-operations-on-one-DbContext bug:
        // the handler must batch the existence check into a single call, never
        // fan out per owner id (that shape previously threw
        // "A second operation was started on this context instance" on any
        // page with 2+ rows -- see design doc GAP 5 / W0-2).
        var tenantId = Guid.NewGuid();
        var ownerIds = Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList();
        var encryptedIds = ownerIds.Select((id, i) => $"enc-{i}").ToList();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        // Must be non-empty -- the handler short-circuits before ever reaching the
        // existence check when there are no active definitions for the entity type
        // (see the "no columns to show" branch), which would make this regression
        // test pass for the wrong reason (early return, not a real batched call).
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        for (var i = 0; i < ownerIds.Count; i++)
        {
            _idEncryption.TryDecrypt($"enc-{i}").Returns(ownerIds[i]);
        }
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>(ownerIds));

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", encryptedIds), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _existence.Received(1).ExistsBatchAsync(
            "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>());
        await _existence.DidNotReceiveWithAnyArgs().ExistsAsync(default!, default, default, default);
    }
}
