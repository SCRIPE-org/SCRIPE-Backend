using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.Commands;

public sealed class BackfillEntityFieldValuesCommandHandlerTests
{
    private readonly ICustomFieldValueRepository _customFieldValues =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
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

    private readonly BackfillEntityFieldValuesCommandHandler _handler;

    /// <summary>
    /// Counts how many times the constructor's IServiceScopeFactory actually resolved a
    /// fresh ICustomFieldsUnitOfWork -- i.e. how many real per-batch scopes FlushBatchAsync
    /// opened. Deliberately counted via a SCOPED (not singleton) registration: singleton
    /// registrations would make a scope-resolved instance and the directly-injected field
    /// the SAME object, so nothing would distinguish "the handler correctly opens a fresh
    /// scope per batch" from a regression that silently uses the injected fields directly
    /// instead -- exactly the batch-poisoning bug class this handler's own fix round found.
    /// Counted on ICustomFieldsUnitOfWork only (not also on IEntityFieldValueRepository) so
    /// one flush's scope resolution isn't double-counted.
    /// </summary>
    private int _scopesCreated;

    public BackfillEntityFieldValuesCommandHandlerTests()
    {
        // Fix Round 1 (see the handler's own doc comment) moved this handler from a
        // per-row DI scope (Step 1.2's idiom) to one fresh scope per BATCH, resolving
        // IEntityFieldValueRepository/ICustomFieldsUnitOfWork from THAT scope inside
        // FlushBatchAsync. Same technique as BackfillFieldDefinitionsCommandHandlerTests:
        // a real, minimal ServiceCollection backs IServiceScopeFactory.CreateScope() --
        // but SCOPED (not singleton) registrations here, each scope resolution still
        // returning the SAME substitute instances via the factory delegates below, so
        // every test can keep asserting against _entityFieldValues/_unitOfWork directly
        // while _scopesCreated proves how many distinct scopes were actually opened.
        var services = new ServiceCollection();
        services.AddScoped<IEntityFieldValueRepository>(_ => _entityFieldValues);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ =>
        {
            _scopesCreated++;
            return _unitOfWork;
        });
        var provider = services.BuildServiceProvider();

        _handler = new BackfillEntityFieldValuesCommandHandler(
            _customFieldValues,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _entityFieldValues,
            _registry,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BackfillEntityFieldValuesCommandHandler>.Instance,
            _l
        );

        _currentUser.IsSuperAdmin.Returns(true);

        // Safe defaults so every test that doesn't care about a particular lookup
        // doesn't NRE on an unconfigured substitute. Individual tests override
        // whichever of these actually matters for that scenario.
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new List<CustomFieldValue>()));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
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
        _entityFieldValues
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        _entityFieldValues
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<EntityFieldValue>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
    }

    private static CustomFieldValue Value(
        Guid id,
        Guid customFieldId,
        Guid? tenantId = null,
        string? valueText = null,
        decimal? valueNumber = null,
        bool? valueBoolean = null,
        DateTime? valueDate = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            CustomFieldId = customFieldId,
            EntityTypeKey = "party.person",
            OwnerEntityId = Guid.NewGuid(),
            ValueText = valueText,
            ValueNumber = valueNumber,
            ValueBoolean = valueBoolean,
            ValueDate = valueDate,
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

    private static FieldOption Option(Guid id, Guid versionId, string labelEn, int sortOrder = 0) =>
        new()
        {
            Id = id,
            FieldVersionId = versionId,
            Key = $"opt-{sortOrder}",
            LabelEn = labelEn,
            SortOrder = sortOrder,
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _customFieldValues.DidNotReceive().AsNoTrackingIgnoreFilters();
    }

    [Fact]
    public async Task Handle_ShouldSkipAlreadyMigratedValues_KeyedById()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var source = Value(valueId, definitionId, valueText: "already-there");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Text),
                }
            );
        // The idempotency check is keyed by EntityFieldValue.Id == source CustomFieldValue.Id
        // (reused verbatim), NOT by CustomFieldId/OwnerEntityId.
        _entityFieldValues
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { valueId });

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesSkippedAlreadyMigrated.Should().Be(1);
        result.Value.ValuesCreated.Should().Be(0);
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipValues_WhenNoFieldDefinitionOrVersionTwinExists()
    {
        // definitionId has no entry at all in the mocked FieldVersion lookup (default
        // empty list from the constructor) -- the owning CustomField was never
        // backfilled by Step 1.2 (or was soft-deleted at that time). Not a failure.
        var definitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var source = Value(valueId, definitionId, valueText: "orphaned");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesSkippedNoDefinitionTwin.Should().Be(1);
        result.Value.ValuesFailed.Should().Be(0);
        result.Value.ValuesCreated.Should().Be(0);
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldWriteBothValueTextAndValueOptionId_ForResolvedSelectValue()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var source = Value(valueId, definitionId, tenantId: tenantId, valueText: "Medium");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        // Status must be Published -- the handler's versionsByDefinitionId lookup
        // filters to FieldVersionStatus.Published before anything else, so a
        // Draft/Deprecated/Archived version here would silently make this look like
        // "no twin" instead of exercising the Select-resolution path under test.
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Select),
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { Option(optionId, versionId, "Medium", sortOrder: 1) });

        EntityFieldValue? captured = null;
        _entityFieldValues
            .AddAsync(Arg.Do<EntityFieldValue>(v => captured = v), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<EntityFieldValue>()));

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesCreated.Should().Be(1);
        captured.Should().NotBeNull();
        // Identity/tenant mapping: EntityFieldValue.Id == CustomFieldValue.Id (reused
        // verbatim) is the ENTIRE basis of this handler's idempotency (D2's convention,
        // same as Step 1.2's FieldDefinition.Id = CustomField.Id) -- a regression that
        // minted a fresh Guid here instead would silently break every re-run's dedupe.
        captured!.Id.Should().Be(valueId);
        captured.TenantId.Should().Be(tenantId);
        captured.EntityTypeKey.Should().Be(source.EntityTypeKey);
        captured.OwnerEntityId.Should().Be(source.OwnerEntityId);
        captured.FieldDefinitionId.Should().Be(definitionId);
        captured.FieldVersionId.Should().Be(versionId);
        captured.ValueText.Should().Be("Medium"); // D12: ValueText always written
        captured.ValueOptionId.Should().Be(optionId);
    }

    [Fact]
    public async Task Handle_ShouldWriteValueTextWithNullValueOptionId_ForUnmatchedSelectLabel()
    {
        // D12: the label no longer matches any current FieldOption (e.g. the source
        // CustomField's Options string was edited after the last FieldOption sync) --
        // the value must NOT be lost, only the option link stays unresolved.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var source = Value(valueId, definitionId, valueText: "Discontinued");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Select),
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { Option(Guid.NewGuid(), versionId, "Small") });

        EntityFieldValue? captured = null;
        _entityFieldValues
            .AddAsync(Arg.Do<EntityFieldValue>(v => captured = v), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<EntityFieldValue>()));

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesCreated.Should().Be(1);
        captured.Should().NotBeNull();
        captured!.ValueText.Should().Be("Discontinued");
        captured.ValueOptionId.Should().BeNull();
    }

    [Theory]
    [InlineData(CustomFieldValueType.Number)]
    [InlineData(CustomFieldValueType.Boolean)]
    [InlineData(CustomFieldValueType.Date)]
    public async Task Handle_ShouldCopyOnlyTheMatchingColumn_ForNonSelectValueTypes(
        CustomFieldValueType type
    )
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var expectedDate = new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc);
        var source = Value(
            valueId,
            definitionId,
            valueNumber: type == CustomFieldValueType.Number ? 42m : null,
            valueBoolean: type == CustomFieldValueType.Boolean ? true : null,
            valueDate: type == CustomFieldValueType.Date ? expectedDate : null
        );
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { Version(versionId, definitionId, type) });

        EntityFieldValue? captured = null;
        _entityFieldValues
            .AddAsync(Arg.Do<EntityFieldValue>(v => captured = v), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<EntityFieldValue>()));

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.Value.ValuesCreated.Should().Be(1);
        captured.Should().NotBeNull();
        captured!.ValueText.Should().BeNull(); // source never set ValueText for these types
        (captured.ValueNumber == (type == CustomFieldValueType.Number ? 42m : (decimal?)null))
            .Should()
            .BeTrue();
        (captured.ValueBoolean == (type == CustomFieldValueType.Boolean ? true : (bool?)null))
            .Should()
            .BeTrue();
        (captured.ValueDate == (type == CustomFieldValueType.Date ? expectedDate : (DateTime?)null))
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldRecordEveryRowInAFailedBatch_NotJustTheTriggeringRow()
    {
        // The highest-value test given this handler's own fix round: a first draft
        // recorded only ONE row as failed per failed batch instead of every pending
        // row. Two source rows land in the SAME (only) batch here, so a single
        // SaveChangesAsync failure must be attributed to BOTH of them, with
        // ValuesCreated staying at 0 for the whole failed batch.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = Value(firstId, definitionId, valueText: "a");
        var second = Value(secondId, definitionId, valueText: "b");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { first, second }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Text),
                }
            );

        // Wrapped so a correct implementation (ex.GetBaseException().Message) must
        // drill past "wrapper" down to the real inner message -- a naive ex.Message
        // would surface "wrapper" instead and this assertion would fail.
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                new InvalidOperationException(
                    "wrapper",
                    new InvalidOperationException("simulated batch failure")
                )
            );

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // batch failures never fail the whole command
        result.Value.ValuesCreated.Should().Be(0);
        result.Value.ValuesFailed.Should().Be(2);
        result.Value.Failures.Should().HaveCount(2);
        result
            .Value.Failures.Select(f => f.SourceCustomFieldValueId)
            .Should()
            .BeEquivalentTo(new[] { firstId, secondId });
        result
            .Value.Failures.Should()
            .OnlyContain(f => f.ErrorMessage == "simulated batch failure");
    }

    [Fact]
    public async Task Handle_ShouldFlushOnceViaTheFinalUnconditionalFlush_ForASourceSetBelowBatchSize()
    {
        // BatchSize is a private const (500) inside the handler. Constructing 500+
        // real fixtures here to trigger the in-loop "if (pending.Count >= BatchSize)"
        // boundary would balloon this test for marginal value -- that boundary is
        // confirmed by code review of BackfillEntityFieldValuesCommandHandler.cs
        // instead. What this test DOES cheaply prove: for a small source set, both
        // rows accumulate in the SAME pending batch and SaveChangesAsync is called
        // exactly once, via the loop's own final unconditional FlushBatchAsync()
        // call after the foreach completes (not a mid-loop batch boundary).
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var first = Value(Guid.NewGuid(), definitionId, valueText: "a");
        var second = Value(Guid.NewGuid(), definitionId, valueText: "b");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { first, second }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Text),
                }
            );

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SourceValuesScanned.Should().Be(2);
        result.Value.ValuesCreated.Should().Be(2);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _entityFieldValues
            .Received(2)
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
        // Proves the scopesCreated counter itself works in the simple, single-batch case
        // (see the above two-batch test for the case that actually distinguishes it from
        // a regressed shared-scope implementation).
        _scopesCreated.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFlushTwice_ForASourceSetJustAboveOneBatch()
    {
        // BatchSize is a private const (500) inside the handler. 501 source rows is the
        // smallest set that crosses the boundary: the first 500 trigger the in-loop
        // "if (pending.Count >= BatchSize)" flush, and the 501st is only picked up by the
        // loop's own final unconditional FlushBatchAsync() call afterward -- two flushes,
        // two SaveChangesAsync calls, two fresh per-batch scopes. The scopesCreated == 2
        // assertion is the part that actually matters: without it, a regression that
        // silently switched FlushBatchAsync back to using the constructor-injected
        // repositories directly (Step 1.2's per-row idiom, or worse, one shared scope for
        // the whole run) would still show SaveChangesAsync called twice and ValuesCreated
        // == 501 here, staying green -- exactly the batch-poisoning bug class this
        // handler's own fix round found and fixed.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sources = Enumerable
            .Range(0, 501)
            .Select(i => Value(Guid.NewGuid(), definitionId, valueText: $"v{i}"))
            .ToList();
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Text),
                }
            );

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SourceValuesScanned.Should().Be(501);
        result.Value.ValuesCreated.Should().Be(501);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        _scopesCreated.Should().Be(2); // 2 batches -> 2 genuinely separate scope resolutions
    }

    [Fact]
    public async Task Handle_ShouldSkipValues_WhenFieldVersionIsNotPublished()
    {
        // The handler's versionsByDefinitionId lookup filters to Status == Published
        // before anything else -- a Draft (or Deprecated/Archived) FieldVersion must be
        // invisible to it, treated identically to "no twin at all" even though a
        // FieldVersion row for this definition DOES exist.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var source = Value(valueId, definitionId, valueText: "draft-schema");
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { definitionId });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(
                        versionId,
                        definitionId,
                        CustomFieldValueType.Text,
                        FieldVersionStatus.Draft
                    ),
                }
            );

        var result = await _handler.Handle(
            new BackfillEntityFieldValuesCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesSkippedNoDefinitionTwin.Should().Be(1);
        result.Value.ValuesFailed.Should().Be(0);
        result.Value.ValuesCreated.Should().Be(0);
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }
}

// --- EF Core Async Query Mock Helpers ---
//
// _customFieldValues.AsNoTrackingIgnoreFilters() returns IQueryable<CustomFieldValue>,
// and the handler chains a bare EF Core ToListAsync(ct) onto it with no further query
// composition. EF's ToListAsync requires the queryable to be (or resolve to) a real
// IAsyncEnumerable<T> -- a plain List<T>.AsQueryable() does not implement that and
// throws at runtime. These helpers make a substituted IQueryable<T> genuinely async-
// enumerable using .NET's real LINQ machinery, same technique already proven in
// Integrations.Application.Tests/Commands/ApiKeyCommandsAndQueriesTests.cs.

public class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    public TestAsyncQueryProvider(IQueryProvider inner)
    {
        _inner = inner;
    }

    public IQueryable CreateQuery(Expression expression)
    {
        return new TestAsyncEnumerable<TEntity>(expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new TestAsyncEnumerable<TElement>(expression);
    }

    public object? Execute(Expression expression)
    {
        return _inner.Execute(expression);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        return _inner.Execute<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken)
    {
        var expectedResultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethods()
            .First(method =>
                method.Name == nameof(IQueryProvider.Execute) && method.IsGenericMethod
            )
            .MakeGenericMethod(expectedResultType)
            .Invoke(_inner, new[] { expression });

        return (TResult)
            typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, new[] { executionResult })!;
    }
}

public class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public TestAsyncEnumerable(IEnumerable<T> enumerable)
        : base(enumerable) { }

    public TestAsyncEnumerable(Expression expression)
        : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
}

public class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    public TestAsyncEnumerator(IEnumerator<T> inner)
    {
        _inner = inner;
    }

    public T Current => _inner.Current;

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> MoveNextAsync()
    {
        return ValueTask.FromResult(_inner.MoveNext());
    }
}
