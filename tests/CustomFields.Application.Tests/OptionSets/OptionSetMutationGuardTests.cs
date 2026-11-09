using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// IsSystemManaged refusal on EVERY mutating path, plus the ownership and dependency guards that sit
/// beside it.
///
/// <para>
/// One class per guard rather than per handler, because the invariant under test spans handlers: a
/// system-managed set must be uneditable through all four of update, add-version, edit-draft and
/// publish. A handler-shaped test file would let a fifth path ship unguarded without any file looking
/// suspiciously empty.
/// </para>
/// </summary>
public sealed class OptionSetMutationGuardTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();
    private static readonly Guid SetId = Guid.NewGuid();
    private static readonly Guid VersionId = Guid.NewGuid();

    private readonly IOptionSetRepository _sets = Substitute.For<IOptionSetRepository>();
    private readonly IOptionSetVersionRepository _versions =
        Substitute.For<IOptionSetVersionRepository>();
    private readonly IOptionSetItemRepository _items = Substitute.For<IOptionSetItemRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _uow = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public OptionSetMutationGuardTests()
    {
        _currentUser.TenantId.Returns(TenantId);
        _clock.UtcNow.Returns(new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc));
        _enc.TryDecrypt("set").Returns(SetId);
        _enc.TryDecrypt("version").Returns(VersionId);
        _enc.Encrypt(Arg.Any<Guid>()).Returns("enc");
    }

    /// <summary>
    /// <paramref name="tenantId"/> is a Guid, not a Guid?, on purpose. An optional Guid? defaulting to
    /// null cannot tell "caller did not say" from "caller means platform-owned", and a test for the
    /// platform case silently became a test for the own-tenant case -- which passed for the wrong
    /// reason. Platform ownership is requested through <see cref="GivenPlatformSet"/> instead.
    /// </summary>
    private OptionSet GivenSet(bool systemManaged = false, Guid? tenantId = null) =>
        GivenSetCore(systemManaged, tenantId ?? TenantId);

    /// <summary>A platform-owned set -- TenantId null, which is what platform ownership IS.</summary>
    private OptionSet GivenPlatformSet(bool systemManaged = false) =>
        GivenSetCore(systemManaged, null);

    private OptionSet GivenSetCore(bool systemManaged, Guid? tenantId)
    {
        var set = new OptionSet
        {
            Id = SetId,
            TenantId = tenantId,
            StableKey = "countries",
            LabelEn = "Countries",
            IsSystemManaged = systemManaged,
        };
        _sets.GetByIdAsync(SetId, Arg.Any<CancellationToken>()).Returns(set);
        return set;
    }

    private OptionSetVersion GivenVersion(
        FieldVersionStatus status = FieldVersionStatus.Draft,
        Guid? tenantId = null
    )
    {
        var version = new OptionSetVersion
        {
            Id = VersionId,
            TenantId = tenantId ?? TenantId,
            OptionSetId = SetId,
            VersionNumber = 1,
            Status = status,
        };
        _versions.GetByIdAsync(VersionId, Arg.Any<CancellationToken>()).Returns(version);
        return version;
    }

    private static IReadOnlyList<OptionSetItemInput> OneItem() =>
        [new OptionSetItemInput("eg", "Egypt")];

    private UpdateOptionSetCommandHandler UpdateSet() => new(_sets, _enc, _uow, _currentUser, _l);

    private DeleteOptionSetCommandHandler DeleteSet() =>
        new(_sets, _versions, _enc, _uow, _currentUser, _l);

    private CreateOptionSetVersionCommandHandler AddVersion() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _l);

    private UpdateOptionSetVersionCommandHandler EditDraft() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _l);

    private PublishOptionSetVersionCommandHandler Publish() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _clock, _l);

    // ── IsSystemManaged, one test per mutating path ─────────────────────────────────────────────

    [Fact]
    public async Task SystemManagedSet_RefusesMetadataUpdate()
    {
        GivenSet(systemManaged: true);

        var result = await UpdateSet()
            .Handle(
                new UpdateOptionSetCommand("set", "Renamed", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SystemManagedSet_RefusesDelete()
    {
        GivenSet(systemManaged: true);

        var result = await DeleteSet()
            .Handle(new DeleteOptionSetCommand("set"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SystemManagedSet_RefusesANewVersion()
    {
        // Adding a version IS editing the set: it is how a set's contents change.
        GivenSet(systemManaged: true);

        var result = await AddVersion()
            .Handle(new CreateOptionSetVersionCommand("set", OneItem()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SystemManagedSet_RefusesADraftItemEdit()
    {
        GivenSet(systemManaged: true);
        GivenVersion();

        var result = await EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand("version", OneItem()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SystemManagedSet_RefusesPublish()
    {
        // Publishing changes which item list every future bind resolves to, so it edits the set's
        // contents as surely as an item change does.
        GivenSet(systemManaged: true);
        GivenVersion();

        var result = await Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ANonSystemManagedSet_IsStillEditable()
    {
        // The control case. Without it, a guard that refused everything unconditionally would pass
        // every test above.
        GivenSet(systemManaged: false);

        var result = await UpdateSet()
            .Handle(
                new UpdateOptionSetCommand("set", "Renamed", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Ownership ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ATenantCannotEditAPlatformOwnedSet()
    {
        // NotFound, not Forbidden: existence is not leaked. And it is checked BEFORE the
        // system-managed guard, so probing another owner's set never returns a Forbidden that would
        // confirm the set is there.
        GivenPlatformSet();

        var result = await UpdateSet()
            .Handle(
                new UpdateOptionSetCommand("set", "Renamed", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ATenantCannotEditAnotherTenantsSet()
    {
        GivenSet(tenantId: OtherTenantId);

        var result = await UpdateSet()
            .Handle(
                new UpdateOptionSetCommand("set", "Renamed", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ATenantCannotEditAnotherTenantsDraftVersion()
    {
        GivenSet();
        GivenVersion(tenantId: OtherTenantId);

        var result = await EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand("version", OneItem()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        // Refused on the version's OWN denormalized tenant, before the parent set is read -- so a
        // foreign version id cannot be used to discover which set it belongs to.
        await _sets.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ── Delete dependency gate ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteIsRefused_WhileAnyFieldIsStillBound()
    {
        GivenSet();
        _versions
            .CountBoundFieldVersionsIgnoringTenantAsync(SetId, Arg.Any<CancellationToken>())
            .Returns(3);

        var result = await DeleteSet()
            .Handle(new DeleteOptionSetCommand("set"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.HasDependentChildren);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteSucceeds_WhenNothingIsBound()
    {
        var set = GivenSet();
        _versions
            .CountBoundFieldVersionsIgnoringTenantAsync(SetId, Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await DeleteSet()
            .Handle(new DeleteOptionSetCommand("set"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _sets.Received(1).Delete(set);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
