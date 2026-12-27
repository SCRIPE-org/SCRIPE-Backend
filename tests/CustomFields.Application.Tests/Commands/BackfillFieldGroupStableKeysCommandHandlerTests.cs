using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// The stable-key backfill — Wave 6 row 6.5.
///
/// WHY THE ASSERTIONS ARE SHAPED THIS WAY
/// --------------------------------------
/// This runs once per environment and its output is permanent: the keys it assigns become immutable
/// identities that a re-import matches on. So the properties that matter are
/// <b>idempotence</b> (a re-run changes nothing), <b>determinism</b> (two environments starting from
/// the same data end up identical), and <b>scope correctness</b> (de-duplication must match the unique
/// index exactly — narrower leaves duplicates the contract migration rejects, wider appends suffixes
/// nobody needed).
/// </summary>
public sealed class BackfillFieldGroupStableKeysCommandHandlerTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private readonly IFieldGroupRepository _groups = Substitute.For<IFieldGroupRepository>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly BackfillFieldGroupStableKeysCommandHandler _sut;

    public BackfillFieldGroupStableKeysCommandHandlerTests()
    {
        _currentUser.IsSuperUser.Returns(true);
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _sut = new BackfillFieldGroupStableKeysCommandHandler(
            _groups,
            _unitOfWork,
            _currentUser,
            _l
        );
    }

    private static FieldGroup Group(
        string labelEn,
        Guid? tenantId = null,
        string entityTypeKey = "staff",
        string stableKey = "",
        int daysOld = 0
    )
    {
        return new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = entityTypeKey,
            LabelEn = labelEn,
            StableKey = stableKey,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(daysOld),
        };
    }

    /// <summary>Ordered the way the repository orders — (CreatedAt, Id) — since that is load-bearing.</summary>
    private void Existing(params FieldGroup[] groups) =>
        _groups
            .GetAllIgnoringTenantIncludingDeletedAsync(Arg.Any<CancellationToken>())
            .Returns(groups.OrderBy(g => g.CreatedAt).ThenBy(g => g.Id).ToArray());

    // ── Authority ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ANonSuperUser_ShouldBeRefused()
    {
        // Defence in depth. The endpoint is already permission-gated and OperationalUserOnly, but this is a
        // cross-tenant one-shot data operation, and this module has already had to retrofit exactly
        // this check onto an ops handler that lacked it.
        _currentUser.IsSuperUser.Returns(false);
        Existing(Group("Contact Details"));

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Assignment ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AGroupWithNoKey_ShouldGetOne()
    {
        var group = Group("Contact Details");
        Existing(group);

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        group.StableKey.Should().Be("contact_details");
        result.Value.Assigned.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AGroupThatAlreadyHasAKey_ShouldBeLeftAlone()
    {
        // Idempotence. A re-run must not reassign, because the key is an identity a re-import matches
        // on -- changing it would orphan every reference in a previously exported bundle.
        var group = Group("Contact Details", stableKey: "hand_authored");
        Existing(group);

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        group.StableKey.Should().Be("hand_authored");
        result.Value.Assigned.Should().Be(0);
        result.Value.AlreadyHadKey.Should().Be(1);
    }

    [Fact]
    public async Task ASecondRun_ShouldBeANoOp()
    {
        // The signal that the backfill is complete and the contract migration can be applied:
        // AlreadyHadKey equals Examined.
        var group = Group("Contact Details");
        Existing(group);
        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        _unitOfWork.ClearReceivedCalls();
        var second = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        second.Value.Assigned.Should().Be(0);
        second.Value.AlreadyHadKey.Should().Be(second.Value.Examined);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NothingToDo_ShouldNotSave()
    {
        // A no-op run must not write. Saving would bump ModifiedAt on every group in the system and
        // make the audit trail claim a change that did not happen.
        Existing(Group("A", stableKey: "a"));

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Collision scope ────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task DuplicateLabelsInTheSameScope_ShouldGetDistinctKeys()
    {
        // Duplicate labels are legal today, so this is the common case, not the edge case.
        var first = Group("Contact Details", TenantA, daysOld: 0);
        var second = Group("Contact Details", TenantA, daysOld: 1);
        Existing(first, second);

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        first.StableKey.Should().Be("contact_details");
        second.StableKey.Should().Be("contact_details_2");
        result.Value.Collisions.Should().Be(1);
    }

    [Fact]
    public async Task TheSameLabelInDifferentTenants_ShouldNotCollide()
    {
        // The uniqueness scope is (TenantId, EntityTypeKey, StableKey). Suffixing across tenants would
        // make every tenant's exported keys depend on what other tenants happen to have named things.
        var a = Group("Contact Details", TenantA);
        var b = Group("Contact Details", TenantB);
        Existing(a, b);

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        a.StableKey.Should().Be("contact_details");
        b.StableKey.Should().Be("contact_details");
        result.Value.Collisions.Should().Be(0);
    }

    [Fact]
    public async Task TheSameLabelOnDifferentEntityTypes_ShouldNotCollide()
    {
        // Entity type is in the key, so "contact" can exist on both staff and player.
        var staff = Group("Contact", TenantA, entityTypeKey: "staff");
        var player = Group("Contact", TenantA, entityTypeKey: "player");
        Existing(staff, player);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        staff.StableKey.Should().Be("contact");
        player.StableKey.Should().Be("contact");
    }

    [Fact]
    public async Task ABackfilledKey_ShouldNotCollideWithAnExistingHandAuthoredOne()
    {
        // The taken-set is seeded from rows that ALREADY have keys, before anything is assigned.
        // Without that seeding the backfill would hand a new row a key the index says is taken.
        var handAuthored = Group("Something Else", TenantA, stableKey: "contact_details");
        var needsKey = Group("Contact Details", TenantA, daysOld: 1);
        Existing(handAuthored, needsKey);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        needsKey.StableKey.Should().Be("contact_details_2");
    }

    [Fact]
    public async Task PlatformAndTenantGroups_ShouldBeSeparateScopes()
    {
        // TenantId null is its own scope. This is also the case the DATABASE cannot protect -- the
        // unique index is auto-filtered to non-null on SqlServer and Oracle -- so the application is
        // the only thing keeping platform keys distinct.
        var platform = Group("Contact Details", tenantId: null);
        var tenant = Group("Contact Details", TenantA);
        Existing(platform, tenant);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        platform.StableKey.Should().Be("contact_details");
        tenant.StableKey.Should().Be("contact_details");
    }

    // ── Determinism ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SuffixOrder_ShouldFollowCreatedAt_NotArrayOrder()
    {
        // What makes two environments produce identical keys, and what makes an interrupted run
        // resumable without renaming anything. Passed in reverse to prove the ordering is the
        // repository's, not the caller's.
        var older = Group("Contact Details", TenantA, daysOld: 0);
        var newer = Group("Contact Details", TenantA, daysOld: 5);
        Existing(newer, older);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        older.StableKey.Should().Be("contact_details");
        newer.StableKey.Should().Be("contact_details_2");
    }

    [Fact]
    public async Task AnUnusableLabel_ShouldStillGetAValidKey()
    {
        // A required column cannot be left empty, and the column is NOT NULL with a "" default -- so a
        // row the slugifier cannot help is exactly the row that would block the contract migration.
        var group = Group("!!!", TenantA);
        Existing(group);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        group.StableKey.Should().NotBeNullOrEmpty();
        group.StableKey.Should().MatchRegex("^[a-z][a-z0-9_]*$", TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task TwoUnusableLabelsInOneScope_ShouldNotCollide()
    {
        // The fallback is seeded from the row's own id precisely so this holds.
        var a = Group("!!!", TenantA, daysOld: 0);
        var b = Group("???", TenantA, daysOld: 1);
        Existing(a, b);

        await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        a.StableKey.Should().NotBe(b.StableKey);
    }

    [Fact]
    public async Task EveryAssignedKey_ShouldBeReportedInTheCounts()
    {
        // The result is how an operator decides whether the contract migration is safe to apply, so
        // the numbers have to add up rather than approximate.
        Existing(
            Group("A", TenantA, daysOld: 0),
            Group("B", TenantA, daysOld: 1),
            Group("C", TenantA, stableKey: "c", daysOld: 2)
        );

        var result = await _sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        result.Value.Examined.Should().Be(3);
        result.Value.Assigned.Should().Be(2);
        result.Value.AlreadyHadKey.Should().Be(1);
        (result.Value.Assigned + result.Value.AlreadyHadKey).Should().Be(result.Value.Examined);
    }

    [Fact]
    public async Task Handle_ShouldOpenPlatformCrossTenantRlsElevation_AndDisposeOnExit()
    {
        var rlsElevation = new RlsElevationScope();
        var sut = new BackfillFieldGroupStableKeysCommandHandler(
            _groups,
            _unitOfWork,
            _currentUser,
            _l,
            rlsElevation
        );

        bool elevatedDuringRead = false;
        _groups
            .GetAllIgnoringTenantIncludingDeletedAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                elevatedDuringRead =
                    rlsElevation.IsElevated
                    && rlsElevation.CurrentReason == RlsElevationReason.PlatformCrossTenant;
                return Array.Empty<FieldGroup>();
            });

        var result = await sut.Handle(new BackfillFieldGroupStableKeysCommand(), default);

        result.IsSuccess.Should().BeTrue();
        elevatedDuringRead.Should().BeTrue();
        rlsElevation.IsElevated.Should().BeFalse();
    }
}
