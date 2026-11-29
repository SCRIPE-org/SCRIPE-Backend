using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// Usage & impact tests for Wave 6 row 6.3.
///
/// The two things asserted hardest are the two that are silent when wrong:
/// <list type="bullet">
/// <item>
/// a platform-owned field counted with the CALLER's tenant scope reports roughly zero while thousands
/// of rows exist, because such a field's values belong to tenants while the definition belongs to
/// none;
/// </item>
/// <item>
/// a tenant admin handed platform-wide numbers, or handed caller-scoped numbers labelled as totals,
/// cannot tell from the figure itself which they got.
/// </item>
/// </list>
/// </summary>
public sealed class GetFieldUsageQueryHandlerTests
{
    private static readonly Guid FieldId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldUsageProbe _usage = Substitute.For<IFieldUsageProbe>();
    private readonly IFieldVisibilityRuleLoader _rules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly GetFieldUsageQueryHandler _sut;

    public GetFieldUsageQueryHandlerTests()
    {
        _ids.TryDecrypt("enc").Returns(FieldId);
        _user.IsSuperAdmin.Returns(false);
        _fields
            .GetActiveByEntityTypeAsync("staff", Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CustomField>());
        _rules
            .LoadAsync(
                Arg.Any<IReadOnlyList<CustomField>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<FieldVisibilityRuleInput>());
        _usage
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(Snapshot(platformWide: false));
        _usage
            .ProbePlatformWideAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(Snapshot(platformWide: true, total: 40_000, tenants: 12));
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());

        _sut = new GetFieldUsageQueryHandler(_fields, _usage, _rules, _ids, _user, _l);
    }

    private static FieldUsageSnapshot Snapshot(
        bool platformWide,
        int total = 300,
        int legacy = 0,
        int tenants = 0
    ) =>
        new(
            TotalValueCount: total,
            ByEntityType: new[] { new FieldUsageByEntityType("staff", total) },
            LegacyValueCount: legacy,
            IsPlatformOwned: platformWide,
            IsPlatformWideScope: platformWide,
            AffectedTenantCount: platformWide ? tenants : null
        );

    private CustomField FieldExists(Guid? tenantId, string? options = null, bool deleted = false)
    {
        var field = new CustomField
        {
            Id = FieldId,
            TenantId = tenantId,
            EntityTypeKey = "staff",
            Key = "jersey_size",
            ValueType = CustomFieldValueType.Select,
            Options = options,
            IsDeleted = deleted,
        };
        _fields.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(field);
        return field;
    }

    private static FieldVisibilityRuleInput Rule(string target, string operandKey) =>
        new(
            target,
            "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\""
                + operandKey
                + "\",\"operator\":\"isNotEmpty\"}}",
            0,
            Guid.NewGuid()
        );

    private void RulesAre(params FieldVisibilityRuleInput[] rules) =>
        _rules
            .LoadAsync(
                Arg.Any<IReadOnlyList<CustomField>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(rules);

    // ── Resolution ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldNotFound_ForAnUndecryptableId()
    {
        _ids.TryDecrypt("junk").Returns((Guid?)null);

        var result = await _sut.Handle(new GetFieldUsageQuery("junk"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldNotFound_ForASoftDeletedField()
    {
        // Unlike the history endpoint, a deleted field's usage is not interesting: the delete already
        // happened, so there is no decision left to inform.
        FieldExists(TenantId, deleted: true);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    // ── Scope: the number and its label ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldUseCallerScope_ForATenantOwnedField()
    {
        FieldExists(TenantId);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.IsPlatformWideScope.Should().BeFalse();
        result.Value.AffectedTenantCount.Should().BeNull();
        await _usage
            .Received(1)
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>());
        await _usage
            .DidNotReceive()
            .ProbePlatformWideAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUsePlatformWideScope_ForAPlatformFieldReadByASuperAdmin()
    {
        FieldExists(tenantId: null);
        _user.IsSuperAdmin.Returns(true);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.IsPlatformWideScope.Should().BeTrue();
        result.Value.TotalValueCount.Should().Be(40_000);
        result.Value.AffectedTenantCount.Should().Be(12);
    }

    [Fact]
    public async Task Handle_ShouldKeepATenantAdminOnCallerScope_ForAPlatformOwnedField()
    {
        // The tenant admin gets a real and useful answer -- how many of THEIR records use the field --
        // but never the cross-organisation totals, and never a tenant count that would disclose how
        // many other organisations use it.
        FieldExists(tenantId: null);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.IsPlatformWideScope.Should().BeFalse();
        result.Value.AffectedTenantCount.Should().BeNull();
        result.Value.TotalValueCount.Should().Be(300);
        await _usage
            .DidNotReceive()
            .ProbePlatformWideAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStillFlagPlatformOwnership_EvenOnCallerScope()
    {
        // Otherwise a tenant admin has no way to know the field is inherited rather than theirs, and
        // would read a caller-scoped count as the whole picture.
        FieldExists(tenantId: null);
        _usage
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(
                new FieldUsageSnapshot(
                    300,
                    new[] { new FieldUsageByEntityType("staff", 300) },
                    0,
                    IsPlatformOwned: true,
                    IsPlatformWideScope: false,
                    AffectedTenantCount: null
                )
            );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.IsPlatformOwned.Should().BeTrue();
        result.Value.IsPlatformWideScope.Should().BeFalse();
    }

    // ── The delete-cost flag ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldFlagDataDestruction_WhenOnlyTheLegacyTableHoldsRows()
    {
        // A definition created before Wave 1's twin backfill can have rows only in the legacy table.
        // A flag reading the new table alone would tell an admin the delete is free.
        FieldExists(TenantId);
        _usage
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(
                new FieldUsageSnapshot(
                    0,
                    Array.Empty<FieldUsageByEntityType>(),
                    LegacyValueCount: 7,
                    IsPlatformOwned: false,
                    IsPlatformWideScope: false,
                    AffectedTenantCount: null
                )
            );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.WouldDestroyDataOnDelete.Should().BeTrue();
        result.Value.TotalValueCount.Should().Be(0);
        result.Value.LegacyValueCount.Should().Be(7);
    }

    [Fact]
    public async Task Handle_ShouldNotFlagDataDestruction_ForAnUnusedField()
    {
        FieldExists(TenantId);
        _usage
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(
                new FieldUsageSnapshot(
                    0,
                    Array.Empty<FieldUsageByEntityType>(),
                    0,
                    false,
                    false,
                    null
                )
            );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.WouldDestroyDataOnDelete.Should().BeFalse();
    }

    // ── Rule impact ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldCountRulesHidingThisField()
    {
        FieldExists(TenantId);
        RulesAre(Rule(target: "jersey_size", operandKey: "status"));

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.RulesHidingThisField.Should().Be(1);
        result.Value.FieldsDependingOnThisField.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldCountOtherFieldsWhoseVisibilityDependsOnThisOne()
    {
        // The impact an admin does not anticipate: deactivating this field makes its value
        // unresolvable, and an unresolvable condition hides every field depending on it.
        FieldExists(TenantId);
        RulesAre(
            Rule(target: "shirt_number", operandKey: "jersey_size"),
            Rule(target: "kit_notes", operandKey: "jersey_size")
        );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.FieldsDependingOnThisField.Should().Be(2);
        result.Value.RulesHidingThisField.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldCountDependentFieldsOnce_WhenTwoRulesHideTheSameField()
    {
        // An admin is deciding about FIELDS that would disappear, not about rule rows. Counting rules
        // would overstate the blast radius of the same single consequence.
        FieldExists(TenantId);
        RulesAre(
            Rule(target: "shirt_number", operandKey: "jersey_size"),
            Rule(target: "shirt_number", operandKey: "jersey_size")
        );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.FieldsDependingOnThisField.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldMatchRuleKeysCaseInsensitively()
    {
        // Same comparison UpdateCustomFieldCommandHandler uses before refusing a deactivation. If the
        // two disagreed, the count shown here would contradict the refusal that follows it.
        FieldExists(TenantId);
        RulesAre(Rule(target: "JERSEY_SIZE", operandKey: "Jersey_Size"));

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.RulesHidingThisField.Should().Be(1);
        result.Value.FieldsDependingOnThisField.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldIgnoreAnUnparseableRuleExpression_WithoutFailing()
    {
        // A rule stored before an operator was retired, or hand-edited in the database, must not take
        // the whole usage page down with it.
        FieldExists(TenantId);
        RulesAre(new FieldVisibilityRuleInput("shirt_number", "not json", 0, Guid.NewGuid()));

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.IsFailure.Should().BeFalse();
        result.Value.FieldsDependingOnThisField.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldSkipTheRuleWalkEntirely_WhenNoRulesExist()
    {
        // The overwhelmingly common case. Asserted so the zero is known to come from "no rules" and
        // not from a parse that silently matched nothing.
        FieldExists(TenantId);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.RulesHidingThisField.Should().Be(0);
        result.Value.FieldsDependingOnThisField.Should().Be(0);
    }

    // ── Options ─────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("Small", 1)]
    [InlineData("Small\nMedium\nLarge", 3)]
    [InlineData("Small\n\n  Medium  \n", 2)]
    public async Task Handle_ShouldCountOptionsTheSameWayTheParserDoes(
        string? options,
        int expected
    )
    {
        // Counted through CustomFieldOptionsParser rather than a hand-rolled split, so the number
        // matches what validation will actually accept as a legal value.
        FieldExists(TenantId, options);

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.OptionCount.Should().Be(expected);
    }

    // ── Breakdown ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldProjectThePerEntityTypeBreakdown()
    {
        FieldExists(TenantId);
        _usage
            .ProbeCallerScopedAsync(Arg.Any<CustomField>(), Arg.Any<CancellationToken>())
            .Returns(
                new FieldUsageSnapshot(
                    130,
                    new[]
                    {
                        new FieldUsageByEntityType("staff", 100),
                        new FieldUsageByEntityType("player", 30),
                    },
                    0,
                    false,
                    false,
                    null
                )
            );

        var result = await _sut.Handle(new GetFieldUsageQuery("enc"), default);

        result.Value.TotalValueCount.Should().Be(130);
        result.Value.ByEntityType.Should().HaveCount(2);
        result.Value.ByEntityType[0].EntityTypeKey.Should().Be("staff");
        result.Value.ByEntityType[0].Count.Should().Be(100);
        result.Value.ByEntityType[1].EntityTypeKey.Should().Be("player");
    }
}
