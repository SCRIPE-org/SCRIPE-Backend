using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// Bounded-batch date migration command tests. Simulates repository paging and
/// <c>excludedIds</c> filtering in memory while dedicated SQLite repository tests
/// verify the EF Core <c>AsQueryableIgnoreFilters</c> query behavior directly.
/// </summary>
public sealed class MoveDateValuesToDateOnlyCommandHandlerTests
{
    private readonly ICustomFieldRepository _customFields =
        Substitute.For<ICustomFieldRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly ICustomFieldValueRepository _customFieldValues =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly MoveDateValuesToDateOnlyCommandHandler _handler;

    /// <summary>
    /// Counts fresh ICustomFieldsUnitOfWork resolutions -- i.e. how many real
    /// per-batch scopes the handler opened, across BOTH tables' passes. Same
    /// technique (and same reasoning) as
    /// BackfillEntityFieldValuesCommandHandlerTests._scopesCreated.
    /// </summary>
    private int _scopesCreated;

    public MoveDateValuesToDateOnlyCommandHandlerTests()
    {
        var services = new ServiceCollection();
        services.AddScoped<ICustomFieldValueRepository>(_ =>
        {
            _scopesCreated++;
            return _customFieldValues;
        });
        services.AddScoped<IEntityFieldValueRepository>(_ =>
        {
            _scopesCreated++;
            return _entityFieldValues;
        });
        services.AddScoped<ICustomFieldsUnitOfWork>(_ => _unitOfWork);
        var provider = services.BuildServiceProvider();

        _handler = new MoveDateValuesToDateOnlyCommandHandler(
            _customFields,
            _fieldVersions,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MoveDateValuesToDateOnlyCommandHandler>.Instance,
            _l
        );

        _currentUser.IsSuperAdmin.Returns(true);

        // Safe defaults so a test that only cares about one table doesn't NRE
        // on the other, and so a handler bug that skips the early-return
        // guard doesn't silently pass by hitting an unconfigured substitute
        // instead of a real assertion failure.
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField>());
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        SetupCustomFieldValueStore(Array.Empty<CustomFieldValue>());
        SetupEntityFieldValueStore(Array.Empty<EntityFieldValue>());
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
    }

    private void SetupCustomFieldValueStore(IReadOnlyList<CustomFieldValue> rows)
    {
        _customFieldValues
            .GetDateValueBatchForMigrationIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var defIds = call.ArgAt<IReadOnlyCollection<Guid>>(0);
                var excluded = call.ArgAt<IReadOnlyCollection<Guid>>(1);
                var batchSize = call.ArgAt<int>(2);
                return rows.Where(v =>
                        defIds.Contains(v.CustomFieldId)
                        && v.ValueDate != null
                        && v.ValueDateOnly == null
                        && !excluded.Contains(v.Id)
                    )
                    .OrderBy(v => v.Id)
                    .Take(batchSize)
                    .ToList();
            });

        _customFieldValues
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var candidates = call.ArgAt<IReadOnlyList<DateValueStampCandidate>>(0);
                var moved = 0;
                var skipped = new List<Guid>();
                foreach (var candidate in candidates)
                {
                    var row = rows.FirstOrDefault(r =>
                        r.Id == candidate.RowId
                        && !r.IsDeleted
                        && r.ValueDate == candidate.ExpectedValueDateUtc
                        && r.ValueDateOnly == null
                    );
                    if (row is null)
                    {
                        skipped.Add(candidate.RowId);
                        continue;
                    }

                    row.ValueDateOnly = candidate.NewValueDateOnly;
                    moved++;
                }

                return Task.FromResult(new DateValueStampBatchResult(moved, skipped));
            });
    }

    private void SetupEntityFieldValueStore(IReadOnlyList<EntityFieldValue> rows)
    {
        _entityFieldValues
            .GetDateValueBatchForMigrationIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var versionIds = call.ArgAt<IReadOnlyCollection<Guid>>(0);
                var excluded = call.ArgAt<IReadOnlyCollection<Guid>>(1);
                var batchSize = call.ArgAt<int>(2);
                return rows.Where(v =>
                        versionIds.Contains(v.FieldVersionId)
                        && v.ValueDate != null
                        && v.ValueDateOnly == null
                        && !excluded.Contains(v.Id)
                    )
                    .OrderBy(v => v.Id)
                    .Take(batchSize)
                    .ToList();
            });

        _entityFieldValues
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var candidates = call.ArgAt<IReadOnlyList<DateValueStampCandidate>>(0);
                var moved = 0;
                var skipped = new List<Guid>();
                foreach (var candidate in candidates)
                {
                    var row = rows.FirstOrDefault(r =>
                        r.Id == candidate.RowId
                        && !r.IsDeleted
                        && r.ValueDate == candidate.ExpectedValueDateUtc
                        && r.ValueDateOnly == null
                    );
                    if (row is null)
                    {
                        skipped.Add(candidate.RowId);
                        continue;
                    }

                    row.ValueDateOnly = candidate.NewValueDateOnly;
                    moved++;
                }

                return Task.FromResult(new DateValueStampBatchResult(moved, skipped));
            });
    }

    private static CustomField DateDefinition(Guid id) =>
        new()
        {
            Id = id,
            EntityTypeKey = "contacts.person",
            Key = "dob",
            LabelEn = "Date of birth",
            ValueType = CustomFieldValueType.Date,
        };

    private static CustomField TextDefinition(Guid id) =>
        new()
        {
            Id = id,
            EntityTypeKey = "contacts.person",
            Key = "notes",
            LabelEn = "Notes",
            ValueType = CustomFieldValueType.Text,
        };

    private static FieldVersion DateVersion(Guid id, Guid definitionId) =>
        new()
        {
            Id = id,
            FieldDefinitionId = definitionId,
            ValueType = CustomFieldValueType.Date,
            Status = FieldVersionStatus.Published,
        };

    private static CustomFieldValue Value(
        Guid id,
        Guid customFieldId,
        DateTime? valueDate,
        DateOnly? valueDateOnly = null,
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            CustomFieldId = customFieldId,
            EntityTypeKey = "contacts.person",
            OwnerEntityId = Guid.NewGuid(),
            ValueDate = valueDate,
            ValueDateOnly = valueDateOnly,
        };

    private static EntityFieldValue EntityValue(
        Guid id,
        Guid definitionId,
        Guid versionId,
        DateTime? valueDate,
        DateOnly? valueDateOnly = null,
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            ValueDate = valueDate,
            ValueDateOnly = valueDateOnly,
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _customFields
            .DidNotReceive()
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldMoveCustomFieldValueRow_UsingTheUtcCalendarDayRule()
    {
        // 23:30 UTC must land on the SAME calendar day (2026-08-17), not
        // shift forward -- proves no local/server timezone conversion is
        // applied anywhere in this path.
        var definitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var residue = new DateTime(2026, 8, 17, 23, 30, 0, DateTimeKind.Utc);
        var row = Value(valueId, definitionId, residue);
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        SetupCustomFieldValueStore(new[] { row });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.CustomFieldValueRowsMoved.Should().Be(1);
        result.Value.CustomFieldValueRowsFailed.Should().Be(0);
        row.ValueDateOnly.Should().Be(new DateOnly(2026, 8, 17));
        row.ValueDate.Should().Be(residue); // R6: residue is retained, never cleared by the move
    }

    [Fact]
    public async Task Handle_ShouldMoveEntityFieldValueRow_UsingTheUtcCalendarDayRule()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var residue = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc);
        var row = EntityValue(valueId, definitionId, versionId, residue);
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { DateVersion(versionId, definitionId) });
        SetupEntityFieldValueStore(new[] { row });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.EntityFieldValueRowsMoved.Should().Be(1);
        result.Value.EntityFieldValueRowsFailed.Should().Be(0);
        row.ValueDateOnly.Should().Be(new DateOnly(2026, 8, 17));
        row.ValueDate.Should().Be(residue);
    }

    [Fact]
    public async Task Handle_ShouldMoveBothTables_InOneRun()
    {
        var dateDefinitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var cfvId = Guid.NewGuid();
        var efvId = Guid.NewGuid();
        var cfvRow = Value(
            cfvId,
            dateDefinitionId,
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );
        var efvRow = EntityValue(
            efvId,
            dateDefinitionId,
            versionId,
            new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        );
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(dateDefinitionId) });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { DateVersion(versionId, dateDefinitionId) });
        SetupCustomFieldValueStore(new[] { cfvRow });
        SetupEntityFieldValueStore(new[] { efvRow });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.Value.CustomFieldValueRowsMoved.Should().Be(1);
        result.Value.EntityFieldValueRowsMoved.Should().Be(1);
        cfvRow.ValueDateOnly.Should().Be(new DateOnly(2026, 1, 1));
        efvRow.ValueDateOnly.Should().Be(new DateOnly(2026, 1, 2));
    }

    [Fact]
    public async Task Handle_ShouldNotTouchCustomFieldValueRow_WhoseOwningDefinitionIsNotDateTyped()
    {
        // Corruption guard: a row with ValueDate residue under a NON-Date
        // definition (the shape a live DateTime row will have once Task 7
        // ships, since DateTime shares ValueDate) must never be converted.
        var textDefinitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var row = Value(
            valueId,
            textDefinitionId,
            new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc)
        );
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { TextDefinition(textDefinitionId) }); // no Date-typed definition at all
        SetupCustomFieldValueStore(new[] { row });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.Value.CustomFieldValueRowsMoved.Should().Be(0);
        row.ValueDateOnly.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipRows_WhoseValueDateOnlyIsAlreadySet()
    {
        // Idempotency filter: a row already converted (by an earlier run)
        // must not be re-touched or re-counted.
        var definitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var alreadyConverted = new DateOnly(2020, 1, 1);
        var row = Value(
            valueId,
            definitionId,
            valueDate: new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc),
            valueDateOnly: alreadyConverted
        );
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        SetupCustomFieldValueStore(new[] { row });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.Value.CustomFieldValueRowsMoved.Should().Be(0);
        row.ValueDateOnly.Should().Be(alreadyConverted); // unchanged
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldConverge_WhenRunASecondTimeAfterAFullRun()
    {
        // THE re-runnability proof: run the command twice against the SAME
        // underlying data (the row objects are mutated in place by the first
        // run, and the second run's query re-evaluates against those SAME
        // objects -- exactly what happens against a real database on a real
        // second invocation).
        var definitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var row = Value(
            valueId,
            definitionId,
            new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc)
        );
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        SetupCustomFieldValueStore(new[] { row });

        var first = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );
        var second = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        first.Value.CustomFieldValueRowsMoved.Should().Be(1);
        second.Value.CustomFieldValueRowsMoved.Should().Be(0);
        second.Value.CustomFieldValueRowsFailed.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRecordEveryRowInAFailedBatch_AndNotRetryWithinTheSameRun()
    {
        // Mirrors BackfillEntityFieldValuesCommandHandler's own highest-value
        // regression test (every row in a failed batch, not just the
        // triggering one), PLUS proves this handler's requery-loop actually
        // terminates instead of re-selecting the same failing rows forever:
        // SaveChangesAsync must be called EXACTLY ONCE even though both rows
        // still match the WHERE clause after the failed save (ValueDateOnly
        // is still null on both) -- only the in-run failedIds exclusion
        // stops the loop from spinning.
        var definitionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = Value(
            firstId,
            definitionId,
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );
        var second = Value(
            secondId,
            definitionId,
            new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        );
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        SetupCustomFieldValueStore(new[] { first, second });
        var excludedSnapshots = new List<Guid[]>();
        _customFieldValues
            .When(x =>
                x.GetDateValueBatchForMigrationIgnoringTenantAsync(
                    Arg.Any<IReadOnlyCollection<Guid>>(),
                    Arg.Any<IReadOnlyCollection<Guid>>(),
                    Arg.Any<int>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(call => excludedSnapshots.Add(call.ArgAt<IReadOnlyCollection<Guid>>(1).ToArray()));
        // Wrapped so a correct implementation (ex.GetBaseException().Message) must
        // drill past "wrapper" down to the real inner message.
        _customFieldValues
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            )
            .ThrowsAsync(
                new InvalidOperationException(
                    "wrapper",
                    new InvalidOperationException("simulated batch failure")
                )
            );

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // batch failures never fail the whole command
        result.Value.CustomFieldValueRowsMoved.Should().Be(0);
        result.Value.CustomFieldValueRowsFailed.Should().Be(2);
        result.Value.CustomFieldValueFailures.Should().HaveCount(2);
        result
            .Value.CustomFieldValueFailures.Select(f => f.RowId)
            .Should()
            .BeEquivalentTo(new[] { firstId, secondId }, options =>
                options.IgnoringCollectionOrder()
            );
        result
            .Value.CustomFieldValueFailures.Should()
            .OnlyContain(f => f.ErrorMessage == "simulated batch failure");
        await _customFieldValues
            .Received(1)
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            );
        excludedSnapshots.Should().HaveCount(2);
        excludedSnapshots[0].Should().BeEmpty();
        excludedSnapshots[1]
            .Should()
            .BeEquivalentTo(new[] { firstId, secondId }, options =>
                options.IgnoringCollectionOrder()
            );
    }

    [Fact]
    public async Task Handle_ShouldPageAcrossMultipleBatches_ForMoreRowsThanOneBatch()
    {
        // BatchSize is a private const (500). 501 matching rows is the
        // smallest set that proves the requery-loop genuinely pages the READ
        // side (not just the write side, unlike this module's other
        // one-shot commands -- R6's new requirement): the first iteration's
        // Take(500) leaves exactly 1 row still matching, picked up by a
        // SECOND iteration, and a third, EMPTY iteration is what actually
        // ends the loop -- that third iteration still opens its own scope
        // and runs its query (finding nothing) before breaking, since the
        // loop only decides to stop AFTER seeing an empty batch. So 3
        // batches -> 3 scopes, but only the 2 non-empty ones call
        // SaveChangesAsync.
        var definitionId = Guid.NewGuid();
        var rows = Enumerable
            .Range(0, 501)
            .Select(i =>
                Value(
                    Guid.NewGuid(),
                    definitionId,
                    new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(i)
                )
            )
            .ToList();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });
        SetupCustomFieldValueStore(rows);

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.Value.CustomFieldValueRowsMoved.Should().Be(501);
        rows.Should().OnlyContain(r => r.ValueDateOnly != null);
        await _customFieldValues
            .Received(2)
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            );
        _scopesCreated.Should().Be(3);
    }

    [Fact]
    public async Task Handle_ShouldMakeNoValueTableCalls_WhenNoDateTypedDefinitionsExist()
    {
        // Cheap short-circuit: an environment with zero Date fields defined
        // should not pay for a value-table round trip on either table.
        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.Value.CustomFieldValueRowsMoved.Should().Be(0);
        result.Value.EntityFieldValueRowsMoved.Should().Be(0);
        await _customFieldValues
            .DidNotReceive()
            .GetDateValueBatchForMigrationIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await _entityFieldValues
            .DidNotReceive()
            .GetDateValueBatchForMigrationIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldOpenPlatformCrossTenantRlsElevation_AcrossBatchedScopes_AndDisposeOnExit()
    {
        var rlsElevation = new RlsElevationScope();
        var services = new ServiceCollection();
        services.AddScoped<ICustomFieldValueRepository>(_ => _customFieldValues);
        services.AddScoped<IEntityFieldValueRepository>(_ => _entityFieldValues);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ => _unitOfWork);
        var provider = services.BuildServiceProvider();

        var handler = new MoveDateValuesToDateOnlyCommandHandler(
            _customFields,
            _fieldVersions,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MoveDateValuesToDateOnlyCommandHandler>.Instance,
            _l,
            rlsElevation
        );

        var defId = Guid.NewGuid();
        var row = Value(Guid.NewGuid(), defId, new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc));
        row.TenantId = Guid.NewGuid();
        bool elevatedDuringInitialRead = false;
        bool elevatedInsideBatchScopeSave = false;
        RlsElevationReason? reasonDuringSave = null;

        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                elevatedDuringInitialRead =
                    rlsElevation.IsElevated
                    && rlsElevation.CurrentReason == RlsElevationReason.PlatformCrossTenant;
                return new List<CustomField> { DateDefinition(defId) };
            });
        SetupCustomFieldValueStore(new[] { row });
        _customFieldValues
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                elevatedInsideBatchScopeSave = rlsElevation.IsElevated;
                reasonDuringSave = rlsElevation.CurrentReason;
                row.ValueDateOnly = new DateOnly(2026, 2, 3);
                return Task.FromResult(new DateValueStampBatchResult(1, Array.Empty<Guid>()));
            });

        var result = await handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.CustomFieldValueRowsMoved.Should().Be(1);
        elevatedDuringInitialRead.Should().BeTrue();
        elevatedInsideBatchScopeSave.Should().BeTrue();
        reasonDuringSave.Should().Be(RlsElevationReason.PlatformCrossTenant);
        rlsElevation.IsElevated.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldNotOpenRlsElevation_WhenCallerIsTenantBoundSuperAdmin()
    {
        var rlsElevation = new RlsElevationScope();
        _currentUser.ClaimTenantId.Returns(Guid.NewGuid());
        var services = new ServiceCollection();
        services.AddScoped<ICustomFieldValueRepository>(_ => _customFieldValues);
        services.AddScoped<IEntityFieldValueRepository>(_ => _entityFieldValues);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ => _unitOfWork);
        var provider = services.BuildServiceProvider();

        var handler = new MoveDateValuesToDateOnlyCommandHandler(
            _customFields,
            _fieldVersions,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MoveDateValuesToDateOnlyCommandHandler>.Instance,
            _l,
            rlsElevation
        );

        var result = await handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        rlsElevation.IsElevated.Should().BeFalse();
        await _customFields
            .DidNotReceive()
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipConcurrentlyModifiedRowAndTerminate_WithoutOverwritingNewDate()
    {
        var definitionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var initialDate = new DateTime(2026, 2, 10, 12, 0, 0, DateTimeKind.Utc);
        var newerConcurrentDate = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        var row = Value(valueId, definitionId, initialDate);

        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { DateDefinition(definitionId) });

        _customFieldValues
            .GetDateValueBatchForMigrationIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var excluded = call.ArgAt<IReadOnlyCollection<Guid>>(1);
                return excluded.Contains(valueId) ? Array.Empty<CustomFieldValue>() : new[] { row };
            });

        _customFieldValues
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                // Concurrent tenant update changed ValueDate after the batch read.
                row.ValueDate = newerConcurrentDate;
                return Task.FromResult(new DateValueStampBatchResult(0, new[] { valueId }));
            });

        var result = await _handler.Handle(
            new MoveDateValuesToDateOnlyCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.CustomFieldValueRowsMoved.Should().Be(0);
        result.Value.CustomFieldValueRowsFailed.Should().Be(1);
        row.ValueDate.Should().Be(newerConcurrentDate);
        row.ValueDateOnly.Should().BeNull();
        await _customFieldValues
            .Received(1)
            .StampDateOnlyConditionallyAsync(
                Arg.Any<IReadOnlyList<DateValueStampCandidate>>(),
                Arg.Any<CancellationToken>()
            );
    }
}
