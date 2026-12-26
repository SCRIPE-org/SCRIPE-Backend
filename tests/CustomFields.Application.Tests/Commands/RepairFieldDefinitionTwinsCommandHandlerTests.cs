using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Wave 1 Step 1.5 Part A, Task 5: closes the zero-coverage gap Task 4's review flagged
/// (Minor finding) for <see cref="RepairFieldDefinitionTwinsCommandHandler"/>. This handler
/// batches its write half via a fresh <see cref="IServiceScopeFactory"/> scope per 500 rows
/// (same idiom as <see cref="BackfillEntityFieldValuesCommandHandler"/>, D16) -- so this suite
/// follows that handler's own hardened test pattern exactly: a real, minimal
/// <see cref="ServiceCollection"/>-backed <see cref="IServiceScopeFactory"/> with a SCOPED (not
/// singleton) counting registration on <see cref="ICustomFieldsUnitOfWork"/>, so
/// per-batch scope isolation is genuinely verifiable rather than merely plausible (see
/// BackfillEntityFieldValuesCommandHandlerTests's own doc comment on <c>_scopesCreated</c> for
/// why singleton registrations would silently hide the exact batch-poisoning regression class
/// that handler's own fix round found).
///
/// The Options reconcile under test here is a faithful reuse of
/// UpdateCustomFieldCommandHandler's own positional match-by-Key logic (twice fixed across
/// Task 3's review rounds): match existing options to desired options by Key, update matches
/// in place preserving Id, add only new keys, and mark surplus Deactivated -- NEVER
/// DeleteRange/soft-delete (FieldOption's (FieldVersionId, Key) unique index has no HasFilter
/// on any of the 3 providers, so a soft-deleted row would still occupy its key and the next
/// repair-sync run reintroducing that key would throw a DbUpdateException). The tests below
/// prove this actually behaves correctly in its NEW batched context, not merely that it
/// compiles.
/// </summary>
public sealed class RepairFieldDefinitionTwinsCommandHandlerTests
{
    private readonly ICustomFieldRepository _customFields =
        Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    // Wave 2 Step 2.1 Task 10: real registry + real handlers (not mocked), same
    // convention SaveEntityCustomFieldValuesCommandHandlerTests/
    // FieldDefinitionBundleBuilderTests already use -- mocking
    // _registry.OwnsOptions(...) would just re-assert "the handler calls what I
    // told it to call" and defeat the point of this rewire's own test coverage.
    private readonly IValueTypeHandlerRegistry _registry = new ValueTypeHandlerRegistry(
        new IValueTypeHandler[]
        {
            new TextValueTypeHandler(
                Substitute.For<ILocalizer>(),
                NullLogger<TextValueTypeHandler>.Instance
            ),
            new NumberValueTypeHandler(Substitute.For<ILocalizer>()),
            new BooleanValueTypeHandler(Substitute.For<ILocalizer>()),
            new DateValueTypeHandler(Substitute.For<ILocalizer>()),
            new SelectValueTypeHandler(Substitute.For<ILocalizer>()),
        }
    );

    private readonly RepairFieldDefinitionTwinsCommandHandler _handler;

    /// <summary>
    /// Counts how many times the constructor's IServiceScopeFactory actually resolved a
    /// fresh ICustomFieldsUnitOfWork -- i.e. how many real per-batch scopes FlushBatchAsync
    /// opened. Same technique (and same reasoning) as
    /// BackfillEntityFieldValuesCommandHandlerTests._scopesCreated: a SCOPED (not singleton)
    /// registration, so a scope-resolved instance and the directly-injected field would be
    /// indistinguishable under a singleton registration -- exactly the batch-poisoning
    /// regression class this counter exists to catch.
    /// </summary>
    private int _scopesCreated;

    public RepairFieldDefinitionTwinsCommandHandlerTests()
    {
        var services = new ServiceCollection();
        services.AddScoped<IFieldDefinitionRepository>(_ => _fieldDefinitions);
        services.AddScoped<IFieldVersionRepository>(_ => _fieldVersions);
        services.AddScoped<IFieldOptionRepository>(_ => _fieldOptions);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ =>
        {
            _scopesCreated++;
            return _unitOfWork;
        });
        var provider = services.BuildServiceProvider();

        _handler = new RepairFieldDefinitionTwinsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _registry,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<RepairFieldDefinitionTwinsCommandHandler>.Instance,
            _l
        );

        _currentUser.IsSuperAdmin.Returns(true);

        // Safe defaults so every test that doesn't care about a particular lookup doesn't
        // NRE on an unconfigured substitute. Individual tests override whichever of these
        // actually matters for that scenario.
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity>());
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition>());
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
    }

    private static Entity Source(
        Guid id,
        Guid? tenantId = null,
        CustomFieldValueType type = CustomFieldValueType.Text,
        string labelEn = "Shirt Size",
        string? options = null,
        DateTime? createdAt = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = labelEn,
            ValueType = type,
            Options = options,
            IsRequired = false,
            IsActive = true,
            SortOrder = 0,
            CreatedAt = createdAt ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

    private static FieldDefinition Twin(
        Guid id,
        Guid? tenantId = null,
        string labelEn = "Stale Label"
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "shirt_size",
            LabelEn = labelEn,
            Status = FieldDefinitionStatus.Published,
        };

    private static FieldVersion Version(
        Guid id,
        Guid definitionId,
        CustomFieldValueType type,
        FieldVersionStatus status = FieldVersionStatus.Published
    ) =>
        new()
        {
            Id = id,
            FieldDefinitionId = definitionId,
            ValueType = type,
            Status = status,
        };

    private static FieldOption Option(Guid id, Guid versionId, string key, string labelEn) =>
        new()
        {
            Id = id,
            FieldVersionId = versionId,
            Key = key,
            LabelEn = labelEn,
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _customFields
            .DidNotReceive()
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldSkipCustomField_AndNeverOpenAScope_WhenNoTwinExistsAtAll()
    {
        // A live CustomField with no FieldDefinition twin yet -- Step 1.2's backfill (or
        // Task 4's Create-time dual-write) never ran for it. Not a failure: counted as
        // TwinsSkippedNoTwin, never added to `pending`, so the final unconditional
        // FlushBatchAsync() call finds nothing to flush and never opens a scope or saves.
        var sourceId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { Source(sourceId) });
        // _fieldDefinitions.GetByIdsIgnoringTenantAsync default (constructor) returns empty --
        // twinsById has no entry for sourceId.

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsSkippedNoTwin.Should().Be(1);
        result.Value.TwinsRepaired.Should().Be(0);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldMirrorDefinitionLevelFieldsAndPlaceholder_ForANonSelectField()
    {
        var sourceId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var source = Source(sourceId, tenantId: tenantId, labelEn: "Fresh Label");
        source.PlaceholderEn = "Fresh placeholder";
        source.PlaceholderAr = "نص جديد";
        source.SortOrder = 7;
        source.IsRequired = true;
        source.IsActive = false;
        var twin = Twin(sourceId, tenantId: tenantId, labelEn: "Stale Label");
        var version = Version(Guid.NewGuid(), twin.Id, CustomFieldValueType.Text);
        version.PlaceholderEn = "Stale placeholder";

        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { source });
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { twin });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(1);
        twin.LabelEn.Should().Be("Fresh Label");
        twin.SortOrder.Should().Be(7);
        twin.IsRequired.Should().BeTrue();
        twin.IsActive.Should().BeFalse(); // D27: own column, never mapped onto Status
        version.PlaceholderEn.Should().Be("Fresh placeholder");
        version.PlaceholderAr.Should().Be("نص جديد");
        _fieldDefinitions.Received(1).UpdateMirroredFields(twin);
        _fieldVersions.Received(1).Update(version);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldSkipVersionAndOptionsMirror_ButStillCountAsRepaired_WhenTwinHasNoPublishedVersion()
    {
        var sourceId = Guid.NewGuid();
        var source = Source(sourceId, labelEn: "Fresh Label");
        var twin = Twin(sourceId, labelEn: "Stale Label");
        // No Published FieldVersion at all for this twin's id -- versionsByDefinitionId
        // has no entry.
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { source });
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { twin });

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(1); // definition-level mirror still counts as repaired
        twin.LabelEn.Should().Be("Fresh Label");
        _fieldDefinitions.Received(1).UpdateMirroredFields(twin);
        _fieldVersions.DidNotReceiveWithAnyArgs().Update(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
        _fieldOptions.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task Handle_ShouldReconcileFieldOptionSet_WithUpdatesAdditionsAndAShrinkTogether_MatchedByKey()
    {
        // The single highest-value test for this handler's Options reconcile: proves the
        // match-by-Key logic (reused verbatim from UpdateCustomFieldCommandHandler, fixed
        // twice across Task 3's review rounds) behaves correctly when a batch row needs
        // ALL THREE outcomes at once -- updates, additions, AND a shrink -- not just one
        // in isolation.
        //
        // Desired (from source.Options = "A\nB\nC\nD", positionally keyed by
        // FieldDefinitionBundleBuilder.BuildOptions): opt-1="A", opt-2="B", opt-3="C", opt-4="D".
        // Existing (hand-crafted, simulating a twin whose option set has drifted over
        // several prior edit/repair cycles): opt-1="OldA", opt-3="OldC", opt-5="Stale".
        //   - opt-1 matches desired opt-1  -> UPDATE in place, Id preserved, LabelEn="A"
        //   - opt-2 has no existing match   -> ADD (brand-new row, Key="opt-2", LabelEn="B")
        //   - opt-3 matches desired opt-3  -> UPDATE in place, Id preserved, LabelEn="C"
        //   - opt-4 has no existing match   -> ADD (brand-new row, Key="opt-4", LabelEn="D")
        //   - opt-5 has no desired match    -> SURPLUS: Update()'d to Status=Deactivated,
        //     NEVER DeleteRange'd (FieldOption's unfiltered unique index means a soft-delete
        //     here would throw a DbUpdateException on the next run that reintroduces "opt-5").
        var sourceId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var source = Source(
            sourceId,
            tenantId: tenantId,
            type: CustomFieldValueType.Select,
            options: "A\nB\nC\nD"
        );
        var twin = Twin(sourceId, tenantId: tenantId);
        var versionId = Guid.NewGuid();
        var version = Version(versionId, twin.Id, CustomFieldValueType.Select);

        var opt1Id = Guid.NewGuid();
        var opt3Id = Guid.NewGuid();
        var opt5Id = Guid.NewGuid();
        // Both start Deactivated -- simulates options left behind by an earlier
        // shrink (fix round 2, e2fadda2) so this test actually proves the
        // reactivate-on-rematch behavior, not just a same-as-default no-op:
        // deleting handler line `live.Status = FieldOptionStatus.Active;` must
        // fail this test, since Option() defaults every FieldOption to Active.
        var existingOpt1 = Option(opt1Id, versionId, "opt-1", "OldA");
        existingOpt1.Status = FieldOptionStatus.Deactivated;
        var existingOpt3 = Option(opt3Id, versionId, "opt-3", "OldC");
        existingOpt3.Status = FieldOptionStatus.Deactivated;
        var existingOpt5 = Option(opt5Id, versionId, "opt-5", "Stale");

        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { source });
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { twin });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { existingOpt1, existingOpt3, existingOpt5 });

        List<FieldOption>? added = null;
        _fieldOptions
            .AddRangeAsync(
                Arg.Do<IEnumerable<FieldOption>>(opts => added = opts.ToList()),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(1);

        // Updates: Id preserved, label re-synced, forced back to Active.
        existingOpt1.LabelEn.Should().Be("A");
        existingOpt1.Id.Should().Be(opt1Id);
        existingOpt1.Status.Should().Be(FieldOptionStatus.Active);
        existingOpt3.LabelEn.Should().Be("C");
        existingOpt3.Id.Should().Be(opt3Id);
        existingOpt3.Status.Should().Be(FieldOptionStatus.Active);
        _fieldOptions.Received(1).Update(existingOpt1);
        _fieldOptions.Received(1).Update(existingOpt3);

        // Additions: brand-new rows for the desired keys with no existing match.
        added.Should().NotBeNull();
        added!.Should().HaveCount(2);
        added.Should().ContainSingle(o => o.Key == "opt-2" && o.LabelEn == "B");
        added.Should().ContainSingle(o => o.Key == "opt-4" && o.LabelEn == "D");

        // Shrink/surplus: Deactivated via Update(), NEVER DeleteRange.
        existingOpt5.Status.Should().Be(FieldOptionStatus.Deactivated);
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o =>
                    o == existingOpt5 && o.Status == FieldOptionStatus.Deactivated
                )
            );
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFlushOnceViaTheFinalUnconditionalFlush_ForASourceSetBelowBatchSize()
    {
        // BatchSize is a private const (500) inside the handler -- confirmed by code review
        // of RepairFieldDefinitionTwinsCommandHandler.cs, same trade-off
        // BackfillEntityFieldValuesCommandHandlerTests documents for its own equivalent test:
        // constructing 500+ real fixtures to hit the in-loop boundary would balloon this test
        // for marginal value. What this DOES cheaply prove: for a small source set, both rows
        // land in the SAME pending batch and SaveChangesAsync is called exactly once, via the
        // loop's own final unconditional FlushBatchAsync() call (not a mid-loop boundary).
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var firstSource = Source(firstId);
        var secondSource = Source(secondId);
        var firstTwin = Twin(firstId);
        var secondTwin = Twin(secondId);
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { firstSource, secondSource });
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { firstTwin, secondTwin });

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(2);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFlushTwiceAndOpenTwoGenuinelySeparateScopes_ForASourceSetJustAboveOneBatch()
    {
        // 501 live CustomFields (each with a twin) is the smallest set that crosses the
        // BatchSize=500 boundary: the first 500 trigger the in-loop "if (pending.Count >=
        // BatchSize)" flush, and the 501st is only picked up by the final unconditional
        // FlushBatchAsync() call after the foreach completes -- two flushes, two
        // SaveChangesAsync calls, two fresh per-batch scopes. _scopesCreated == 2 is the
        // assertion that actually matters: without it, a regression that silently switched
        // FlushBatchAsync back to the constructor-injected repositories directly (or one
        // shared scope for the whole run) would still show SaveChangesAsync called twice and
        // TwinsRepaired == 501 here, staying green -- exactly the batch-poisoning bug class
        // BackfillEntityFieldValuesCommandHandler's own fix round found and fixed, which
        // Task 4's doc comment explicitly says this handler mirrors.
        var sources = new List<Entity>();
        var twins = new List<FieldDefinition>();
        for (var i = 0; i < 501; i++)
        {
            var id = Guid.NewGuid();
            sources.Add(Source(id, labelEn: $"Label {i}"));
            twins.Add(Twin(id));
        }
        _customFields.GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>()).Returns(sources);
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(twins);

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(501);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(2); // 2 batches -> 2 genuinely separate scope resolutions
    }

    [Fact]
    public async Task Handle_ShouldRecordEveryRowInAFailedBatch_NotJustTheTriggeringRow()
    {
        // Same batch-level failure granularity BackfillEntityFieldValuesCommandHandler's own
        // doc comment discloses, and the same first-draft bug class its own fix round found
        // (only ONE row recorded as failed per failed batch, instead of every pending row).
        // Two source rows land in the SAME (only) batch here, so a single SaveChangesAsync
        // failure must be attributed to BOTH of them, with TwinsRepaired staying at 0 for the
        // whole failed batch.
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var firstSource = Source(firstId);
        var secondSource = Source(secondId);
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { firstSource, secondSource });
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { Twin(firstId), Twin(secondId) });

        // Wrapped so a correct implementation (ex.GetBaseException().Message) must drill past
        // "wrapper" down to the real inner message -- a naive ex.Message would surface
        // "wrapper" instead and this assertion would fail.
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                new InvalidOperationException(
                    "wrapper",
                    new InvalidOperationException("simulated batch failure")
                )
            );

        var result = await _handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // batch failures never fail the whole command
        result.Value.TwinsRepaired.Should().Be(0);
        result.Value.Failures.Should().HaveCount(2);
        result
            .Value.Failures.Select(f => f.CustomFieldId)
            .Should()
            .BeEquivalentTo(new[] { firstId, secondId });
        result
            .Value.Failures.Should()
            .OnlyContain(f => f.ErrorMessage == "simulated batch failure");
    }

    [Fact]
    public void RepairTwinsPermission_IsPlatformOnly()
    {
        // Step 1.2's own final-review lesson (commit 4c70fb41): a cross-tenant,
        // SuperAdmin-only data-migration permission missing PlatformOnly: true gets
        // auto-granted to every tenant with the module enabled by
        // TenantPermissionManager -- the in-handler IsSuperAdmin check still blocks misuse,
        // but every tenant's permission catalog would carry an operation that always 403s
        // for them. A dedicated test against the real registration (not just a one-time
        // reviewer read, as Task 4's own review did) is what actually prevents this
        // regressing.
        var permission = new CustomFieldsPermissionProvider()
            .GetPermissions()
            .Single(p => p.Resource == "custom-fields" && p.Action == "repair-twins");

        permission.PlatformOnly.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldOpenPlatformCrossTenantRlsElevation_AndDisposeOnExit()
    {
        var rlsElevation = new RlsElevationScope();
        var services = new ServiceCollection();
        services.AddScoped<IFieldDefinitionRepository>(_ => _fieldDefinitions);
        services.AddScoped<IFieldVersionRepository>(_ => _fieldVersions);
        services.AddScoped<IFieldOptionRepository>(_ => _fieldOptions);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ => _unitOfWork);
        var provider = services.BuildServiceProvider();

        var handler = new RepairFieldDefinitionTwinsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _registry,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<RepairFieldDefinitionTwinsCommandHandler>.Instance,
            _l,
            rlsElevation
        );

        bool elevatedDuringRead = false;
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                elevatedDuringRead =
                    rlsElevation.IsElevated
                    && rlsElevation.CurrentReason == RlsElevationReason.PlatformCrossTenant;
                return new List<Entity>();
            });

        var result = await handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevatedDuringRead.Should().BeTrue();
        rlsElevation.IsElevated.Should().BeFalse();
    }
}
