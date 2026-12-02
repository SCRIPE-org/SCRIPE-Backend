using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// The version chain: creating a draft, editing a draft, and the one-Published-per-set invariant that
/// publishing enforces procedurally because no database constraint does.
/// </summary>
public sealed class OptionSetVersionLifecycleTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid SetId = Guid.NewGuid();
    private static readonly Guid VersionId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

    private readonly IOptionSetRepository _sets = Substitute.For<IOptionSetRepository>();
    private readonly IOptionSetVersionRepository _versions =
        Substitute.For<IOptionSetVersionRepository>();
    private readonly IOptionSetItemRepository _items = Substitute.For<IOptionSetItemRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _uow = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly Guid _actorId = Guid.NewGuid();

    public OptionSetVersionLifecycleTests()
    {
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.Id.Returns(_actorId);
        _clock.UtcNow.Returns(Now);
        _enc.TryDecrypt("set").Returns(SetId);
        _enc.TryDecrypt("version").Returns(VersionId);
        _enc.Encrypt(Arg.Any<Guid>()).Returns("enc");

        var set = new OptionSet
        {
            Id = SetId,
            TenantId = TenantId,
            StableKey = "age_groups",
            LabelEn = "Age Groups",
        };
        _sets.GetByIdAsync(SetId, Arg.Any<CancellationToken>()).Returns(set);
    }

    private OptionSetVersion GivenVersion(FieldVersionStatus status)
    {
        var version = new OptionSetVersion
        {
            Id = VersionId,
            TenantId = TenantId,
            OptionSetId = SetId,
            VersionNumber = 2,
            Status = status,
        };
        _versions.GetByIdAsync(VersionId, Arg.Any<CancellationToken>()).Returns(version);
        return version;
    }

    private CreateOptionSetVersionCommandHandler AddVersion() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _l);

    private UpdateOptionSetVersionCommandHandler EditDraft() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _l);

    private PublishOptionSetVersionCommandHandler Publish() =>
        new(_sets, _versions, _items, _enc, _uow, _currentUser, _clock, _l);

    // ── Creating a version ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateVersion_TakesTheNextNumberAfterTheHighestEverUsed_AndStartsAsDraft()
    {
        _versions.GetMaxVersionNumberAsync(SetId, Arg.Any<CancellationToken>()).Returns(4);

        OptionSetVersion? captured = null;
        await _versions.AddAsync(
            Arg.Do<OptionSetVersion>(v => captured = v),
            Arg.Any<CancellationToken>()
        );

        var result = await AddVersion()
            .Handle(
                new CreateOptionSetVersionCommand(
                    "set",
                    [new OptionSetItemInput("u18", "Under 18")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        captured!.VersionNumber.Should().Be(5);
        // Never straight to Published: that would bypass the only place the one-Published invariant is
        // enforced.
        captured.Status.Should().Be(FieldVersionStatus.Draft);
        captured
            .TenantId.Should()
            .Be(TenantId, "denormalized from the parent set, not from the caller");
    }

    [Fact]
    public async Task CreateVersion_RefusesAnEmptyItemList()
    {
        // Not a harmless no-op: binding a field to an empty version would deactivate every set-owned
        // option that field shows.
        var result = await AddVersion()
            .Handle(new CreateOptionSetVersionCommand("set", []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateVersion_RefusesDuplicateKeys_CaseInsensitively()
    {
        // Case-insensitive because the bind-time collision check is. A version holding both "u18" and
        // "U18" would pass a case-sensitive check here and then collide against a single local option
        // at bind time, where the refusal is far harder to interpret.
        var result = await AddVersion()
            .Handle(
                new CreateOptionSetVersionCommand(
                    "set",
                    [
                        new OptionSetItemInput("u18", "Under 18"),
                        new OptionSetItemInput("U18", "Under 18"),
                    ]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Editing a draft ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task EditDraft_RefusesAPublishedVersion()
    {
        // A Published version is what stored values were captured against. Editing it changes
        // retroactively what those values mean, with no record that it happened.
        GivenVersion(FieldVersionStatus.Published);

        var result = await EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand(
                    "version",
                    [new OptionSetItemInput("u18", "Under 18")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditDraft_ResurrectsASoftDeletedRowRatherThanInsertingItsKeyTwice()
    {
        // The (OptionSetVersionId, Key) unique index has no soft-delete filter, so the removed row
        // still occupies "u18". An insert here would be refused by the database at SaveChanges.
        GivenVersion(FieldVersionStatus.Draft);

        var removed = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetVersionId = VersionId,
            Key = "u18",
            LabelEn = "Old label",
            IsDeleted = true,
            DeletedAt = Now,
        };
        _items
            .GetByVersionIdIncludingDeletedAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns([removed]);

        var result = await EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand(
                    "version",
                    [new OptionSetItemInput("u18", "Under 18")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        removed.IsDeleted.Should().BeFalse();
        removed.DeletedAt.Should().BeNull();
        removed.LabelEn.Should().Be("Under 18");
        _items.Received(1).Update(removed);
        await _items
            .DidNotReceive()
            .AddRangeAsync(Arg.Any<IEnumerable<OptionSetItem>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditDraft_SoftDeletesARowWhoseKeyIsNoLongerSubmitted()
    {
        GivenVersion(FieldVersionStatus.Draft);

        var dropped = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetVersionId = VersionId,
            Key = "u16",
            LabelEn = "Under 16",
        };
        _items
            .GetByVersionIdIncludingDeletedAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns([dropped]);

        var result = await EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand(
                    "version",
                    [new OptionSetItemInput("u18", "Under 18")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        _items.Received(1).Delete(dropped);
    }

    // ── Publishing: exactly one Published per set ───────────────────────────────────────────────

    [Fact]
    public async Task Publish_DemotesTheIncumbentToDeprecated_AndPromotesTheDraft_InOneSave()
    {
        // The invariant, enforced procedurally: there is no database constraint behind it, the same
        // choice FieldVersionStatus documents for FieldVersion. Demote first, then promote, both in one
        // SaveChangesAsync so no window exists in which the set has two Published versions or none.
        var draft = GivenVersion(FieldVersionStatus.Draft);
        var incumbent = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OptionSetId = SetId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
        };
        _versions
            .GetPublishedBySetIdAsync(SetId, Arg.Any<CancellationToken>())
            .Returns([incumbent]);
        _items
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns([
                new OptionSetItem
                {
                    Id = Guid.NewGuid(),
                    OptionSetVersionId = VersionId,
                    Key = "u18",
                    LabelEn = "Under 18",
                },
            ]);

        var result = await Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Deprecated, NOT Archived: field versions bound to it are still bound, so its item list must
        // stay interpretable. Archiving would claim the opposite.
        incumbent.Status.Should().Be(FieldVersionStatus.Deprecated);
        draft.Status.Should().Be(FieldVersionStatus.Published);
        draft.PublishedAtUtc.Should().Be(Now);
        draft.PublishedBy.Should().Be(_actorId);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_DemotesEveryIncumbent_NotJustOne()
    {
        // A list, not a single row: if the invariant has ever been broken, the handler that exists to
        // restore it must be able to see every offender rather than fix one and leave the rest.
        GivenVersion(FieldVersionStatus.Draft);
        var first = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            OptionSetId = SetId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
        };
        var second = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            OptionSetId = SetId,
            VersionNumber = 3,
            Status = FieldVersionStatus.Published,
        };
        _versions
            .GetPublishedBySetIdAsync(SetId, Arg.Any<CancellationToken>())
            .Returns([first, second]);
        _items
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns([
                new OptionSetItem
                {
                    Id = Guid.NewGuid(),
                    OptionSetVersionId = VersionId,
                    Key = "u18",
                    LabelEn = "Under 18",
                },
            ]);

        var result = await Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        first.Status.Should().Be(FieldVersionStatus.Deprecated);
        second.Status.Should().Be(FieldVersionStatus.Deprecated);
    }

    [Fact]
    public async Task Publish_RefusesAnythingThatIsNotADraft()
    {
        GivenVersion(FieldVersionStatus.Published);

        var result = await Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publish_RefusesAVersionWithNoItems()
    {
        GivenVersion(FieldVersionStatus.Draft);
        _items
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<OptionSetItem>());

        var result = await Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
