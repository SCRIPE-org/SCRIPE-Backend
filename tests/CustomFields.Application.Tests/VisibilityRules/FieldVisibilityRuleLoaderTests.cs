using AstraFlow.Assertions;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.VisibilityRules;

/// <summary>
/// Tests for the shared rule loader — Wave 5 row 5.3.
///
/// The translation this type performs is the awkward part of the whole wave, and it exists in one place
/// precisely so it can be tested once: a rule is stored against a <c>FieldVersion</c>, while the
/// evaluator, the value payload and Tier 1's restrictions all speak <c>CustomField.Key</c>, and the
/// bridge is a REUSED PRIMARY KEY (<c>FieldDefinition.Id == CustomField.Id</c>) rather than a foreign
/// key. Nothing in the schema enforces that convention, so it gets asserted here.
/// </summary>
public sealed class FieldVisibilityRuleLoaderTests
{
    private readonly IFieldVersionRepository _versions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldVisibilityRuleRepository _rules =
        Substitute.For<IFieldVisibilityRuleRepository>();
    private readonly FieldVisibilityRuleLoader _sut;

    private static readonly Guid ReasonFieldId = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    private static readonly Guid StatusFieldId = Guid.Parse("cccccccc-0000-0000-0000-000000000002");
    private static readonly Guid ReasonV1 = Guid.Parse("cccccccc-0000-0000-0000-000000000101");
    private static readonly Guid ReasonV2 = Guid.Parse("cccccccc-0000-0000-0000-000000000102");

    public FieldVisibilityRuleLoaderTests()
    {
        _sut = new FieldVisibilityRuleLoader(_versions, _rules);
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRule>());
    }

    private static List<CustomField> Definitions() =>
        [
            new()
            {
                Id = StatusFieldId,
                EntityTypeKey = "contacts.person",
                Key = "status",
                LabelEn = "Status",
            },
            new()
            {
                Id = ReasonFieldId,
                EntityTypeKey = "contacts.person",
                Key = "reason",
                LabelEn = "Reason",
            },
        ];

    private static FieldVersion Version(
        Guid id,
        Guid definitionId,
        int number,
        FieldVersionStatus status
    ) =>
        new()
        {
            Id = id,
            FieldDefinitionId = definitionId,
            VersionNumber = number,
            Status = status,
            ValueType = CustomFieldValueType.Text,
        };

    private static FieldVisibilityRule Rule(
        Guid versionId,
        int priority = 0,
        FieldVisibilityRuleType type = FieldVisibilityRuleType.Context
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            FieldVersionId = versionId,
            RuleType = type,
            Priority = priority,
            ExpressionJson =
                """{"version":1,"visibleWhen":{"fieldKey":"status","operator":"isEmpty"}}""",
        };

    [Fact]
    public async Task LoadAsync_ShouldMapARuleToItsTargetFieldKey()
    {
        // The load-bearing assertion: FieldDefinition.Id == CustomField.Id is a CONVENTION (ruling D2),
        // not a foreign key, so this is the only thing proving the bridge holds.
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Published),
                }
            );
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRule> { Rule(ReasonV1, priority: 7) });

        var result = await _sut.LoadAsync(Definitions(), null);

        var input = result.Single();
        input.TargetFieldKey.Should().Be("reason");
        input.Priority.Should().Be(7);
        input.RuleType.Should().Be(FieldVisibilityRuleType.Context);
    }

    [Fact]
    public async Task LoadAsync_ShouldReturnEmpty_ForNoDefinitions()
    {
        (await _sut.LoadAsync([], null)).Should().BeEmpty();
        (await _sut.LoadAsync(null!, null)).Should().BeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ShouldNotQueryRules_WhenNoDefinitionHasAPublishedVersion()
    {
        // A twin-less field can carry no rules -- ruling R2a refuses creating one -- so this is a
        // provable short-circuit rather than a fail-open, and it saves a query on every save and read
        // for any entity type whose fields predate the versioning tables.
        var result = await _sut.LoadAsync(Definitions(), null);

        result.Should().BeEmpty();
        await _rules
            .DidNotReceive()
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LoadAsync_ShouldIgnoreVersionsThatAreNotPublished()
    {
        // Draft/Deprecated/Archived versions exist in the schema. Only the Published one governs.
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Draft),
                }
            );

        var result = await _sut.LoadAsync(Definitions(), null);

        result.Should().BeEmpty();
        await _rules
            .DidNotReceive()
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LoadAsync_ShouldPickTheHighestPublishedVersion()
    {
        // The unique index is (FieldDefinitionId, VersionNumber), so several versions per definition are
        // legal even though only one is minted today. Ruling R2d: rules follow the CURRENTLY Published
        // version, because rules are configuration and editing one must affect existing records.
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Published),
                    Version(ReasonV2, ReasonFieldId, 2, FieldVersionStatus.Published),
                }
            );

        await _sut.LoadAsync(Definitions(), null);

        await _rules
            .Received(1)
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(ReasonV2)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LoadAsync_ShouldUseAPassedInVersionMap_WithoutQueryingVersions()
    {
        // The save handler already builds this map before its own loop, so passing it through avoids a
        // second identical query on the hottest write path.
        var provided = new Dictionary<Guid, FieldVersion>
        {
            [ReasonFieldId] = Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Published),
        };
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRule> { Rule(ReasonV1) });

        var result = await _sut.LoadAsync(Definitions(), provided);

        result.Single().TargetFieldKey.Should().Be("reason");
        await _versions
            .DidNotReceive()
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LoadAsync_ShouldDropARuleWhoseVersionDoesNotMapToAnyDefinition()
    {
        // Unreachable through the id set the loader itself builds, but a rule with no resolvable target
        // must never be allowed to hide an unrelated field, so it is dropped rather than guessed at.
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Published),
                }
            );
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRule> { Rule(Guid.NewGuid()) });

        (await _sut.LoadAsync(Definitions(), null)).Should().BeEmpty();
    }

    [Fact]
    public async Task LoadAsync_ShouldCarryANonContextRuleTypeThrough()
    {
        // Not filtered out here: the evaluator hides such a field with an accurate diagnostic. Dropping
        // it at load time would make a Permission row silently SHOW the field instead.
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(ReasonV1, ReasonFieldId, 1, FieldVersionStatus.Published),
                }
            );
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVisibilityRule> { Rule(ReasonV1, type: FieldVisibilityRuleType.Role) }
            );

        var result = await _sut.LoadAsync(Definitions(), null);

        result.Single().RuleType.Should().Be(FieldVisibilityRuleType.Role);
    }
}
