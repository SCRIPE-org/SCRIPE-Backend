using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Queries;
using CustomFields.Application.Tests.Commands;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// Unit tests for ReconcileEntityFieldValuesQueryHandler (Wave 1 Step 1.3, design
/// spec §8, ruling D15). This handler has no IServiceScopeFactory / per-row DI
/// scope machinery (unlike the backfill command handler in the same wave), so
/// setup here is a plain four-repository substitute with no ServiceCollection
/// plumbing. Reuses the TestAsyncEnumerable/TestAsyncQueryProvider/TestAsyncEnumerator
/// EF-async-mock helpers already defined in
/// BackfillEntityFieldValuesCommandHandlerTests.cs (Commands namespace) rather
/// than duplicating them -- same technique, same assembly.
/// </summary>
public sealed class ReconcileEntityFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldValueRepository _customFieldValues =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions =
        Substitute.For<IEntityFieldValueOptionRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    // Wave 2 Step 2.1 Task 10: real registry + real handlers (not mocked), same
    // convention SaveEntityCustomFieldValuesCommandHandlerTests/
    // FieldDefinitionBundleBuilderTests already use -- mocking
    // _registry.OwnsOptions(...) would just re-assert "the handler calls what I
    // told it to call" and defeat the point of this rewire's own test coverage.
    // Wave 3.1 Task 9: MultiSelectValueTypeHandler added so isSelect's real,
    // production behaviour for a MultiSelect row (HasOptions: true, Task 8) is
    // exercised here too, not just isMultiSelect's own independent
    // valueType == CustomFieldValueType.MultiSelect check.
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
            new MultiSelectValueTypeHandler(Substitute.For<ILocalizer>()),
        }
    );

    private readonly ReconcileEntityFieldValuesQueryHandler _handler;

    public ReconcileEntityFieldValuesQueryHandlerTests()
    {
        // The reconcile handler is now gated on IsSuperAdmin. Granted here so every test below keeps
        // exercising the RECONCILIATION REPORT, which is what this file is for; the gate itself needs
        // its own tests alongside whatever change introduced it.
        _currentUser.IsSuperAdmin.Returns(true);

        _handler = new ReconcileEntityFieldValuesQueryHandler(
            _customFieldValues,
            _entityFieldValues,
            _fieldOptions,
            _fieldVersions,
            _entityFieldValueOptions,
            _registry,
            _entityTypes,
            _currentUser,
            _l
        );

        // Safe empty defaults so a test that only cares about one side of the
        // comparison doesn't have to wire up every repository explicitly.
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new List<CustomFieldValue>()));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new List<EntityFieldValue>()));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new List<FieldOption>()));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValueOption>(new List<EntityFieldValueOption>())
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
    }

    private static CustomFieldValue SourceValue(
        Guid id,
        Guid definitionId,
        string? valueText = null,
        string entityTypeKey = "party.person",
        decimal? valueNumber = null,
        bool? valueBoolean = null,
        DateTime? valueDate = null,
        DateOnly? valueDateOnly = null,
        string? valueTimeZoneId = null,
        string? valueLongText = null,
        string? valueCurrencyCode = null,
        string? valueTargetEntityTypeKey = null,
        Guid? valueTargetEntityId = null
    ) =>
        new()
        {
            Id = id,
            CustomFieldId = definitionId,
            EntityTypeKey = entityTypeKey,
            OwnerEntityId = Guid.NewGuid(),
            ValueText = valueText,
            ValueNumber = valueNumber,
            ValueBoolean = valueBoolean,
            ValueDate = valueDate,
            ValueDateOnly = valueDateOnly,
            ValueTimeZoneId = valueTimeZoneId,
            ValueLongText = valueLongText,
            ValueCurrencyCode = valueCurrencyCode,
            ValueTargetEntityTypeKey = valueTargetEntityTypeKey,
            ValueTargetEntityId = valueTargetEntityId,
        };

    private static EntityFieldValue TargetValue(
        Guid id,
        Guid definitionId,
        Guid versionId,
        string? valueText = null,
        Guid? valueOptionId = null,
        string entityTypeKey = "party.person",
        decimal? valueNumber = null,
        bool? valueBoolean = null,
        DateTime? valueDate = null,
        DateOnly? valueDateOnly = null,
        string? valueTimeZoneId = null,
        string? valueLongText = null,
        string? valueCurrencyCode = null,
        string? valueTargetEntityTypeKey = null,
        Guid? valueTargetEntityId = null
    ) =>
        new()
        {
            Id = id,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            EntityTypeKey = entityTypeKey,
            OwnerEntityId = Guid.NewGuid(),
            ValueText = valueText,
            ValueOptionId = valueOptionId,
            ValueNumber = valueNumber,
            ValueBoolean = valueBoolean,
            ValueDate = valueDate,
            ValueDateOnly = valueDateOnly,
            ValueTimeZoneId = valueTimeZoneId,
            ValueLongText = valueLongText,
            ValueCurrencyCode = valueCurrencyCode,
            ValueTargetEntityTypeKey = valueTargetEntityTypeKey,
            ValueTargetEntityId = valueTargetEntityId,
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

    private static FieldOption Option(Guid id, Guid versionId, string labelEn) =>
        new()
        {
            Id = id,
            FieldVersionId = versionId,
            Key = "opt",
            LabelEn = labelEn,
        };

    // Wave 3.1 Task 9: one EntityFieldValueOption child row. tenantId defaults to
    // the SAME value as the parent in every test that doesn't specifically probe
    // the tenant-mirror check, via the caller passing target.TenantId explicitly --
    // there is no implicit "inherit from parent" here, matching the entity's own
    // doc comment ("mirrors the parent... written from the parent, never
    // independently") being a WRITE-time guarantee the reconciliation check exists
    // specifically to verify, not something this test helper should silently
    // enforce for it.
    private static EntityFieldValueOption ChildOption(
        Guid entityFieldValueId,
        Guid fieldOptionId,
        int sortOrder,
        Guid? tenantId
    ) =>
        new()
        {
            EntityFieldValueId = entityFieldValueId,
            FieldOptionId = fieldOptionId,
            SortOrder = sortOrder,
            TenantId = tenantId,
            OptionLabelSnapshot = "snapshot",
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        // The gate this handler's own doc comment calls "defense in depth": the ops endpoint is
        // already [PermissionRequired] + [AdminOnly] with a PlatformOnly permission, but that only
        // proves "no tenantId claim", not "is the platform Super Admin" -- so the handler re-checks
        // IsSuperAdmin itself before touching any repository. Every other test in this file grants
        // IsSuperAdmin via the constructor's default setup; this is the one that denies it and
        // proves the refusal actually fires, matching the sibling backfill/repair/sweep command
        // handlers' own Handle_ShouldReturnForbidden_WhenNotSuperAdmin tests.
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _customFieldValues.DidNotReceive().AsNoTrackingIgnoreFilters();
    }

    [Fact]
    public async Task Handle_ShouldReportExactRowSetParity_WhenEveryFilteredSourceRowHasAMatchingTarget()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sources = Enumerable
            .Range(0, 3)
            .Select(_ => SourceValue(Guid.NewGuid(), definitionId, valueText: "v"))
            .ToList();
        var targets = sources
            .Select(s => TargetValue(s.Id, definitionId, versionId, valueText: s.ValueText))
            .ToList();
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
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
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(3);
        result.Value.TargetValueCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_ShouldReportParityFailure_NotThrow_WhenFilteredSourceAndTargetCountsDiffer()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sources = Enumerable
            .Range(0, 3)
            .Select(_ => SourceValue(Guid.NewGuid(), definitionId, valueText: "v"))
            .ToList();
        // Only 2 of the 3 filtered source rows have been migrated to the target side.
        var targets = sources
            .Take(2)
            .Select(s => TargetValue(s.Id, definitionId, versionId, valueText: s.ValueText))
            .ToList();
        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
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
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // reported, never thrown
        result.Value.RowSetParity.Should().BeFalse();
        result.Value.FilteredSourceValueCount.Should().Be(3);
        result.Value.TargetValueCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldExcludeSourceValue_WhenItsDefinitionHasNoPublishedFieldVersionTwin()
    {
        // Deliberately asymmetric: 2 genuinely-migrated rows + 1 orphan, not 1-and-1.
        // A symmetric 1-migrated/1-orphan fixture can't distinguish "orphan correctly
        // excluded" from a regression that inverts the filter's polarity entirely
        // (e.g. definitionIdsWithPublishedVersion.Contains(...) flipped to
        // !...Contains(...), or Status == Published swapped for Status == Draft) --
        // both would still produce FilteredSourceValueCount == 1 / RowSetParity ==
        // true against a 1/1 fixture. With 2 real + 1 orphan, FilteredSourceValueCount
        // only comes out to exactly 2 if the orphan is genuinely excluded AND both real
        // migrated values are genuinely included; a polarity inversion would either
        // include the orphan (producing 3) or exclude a real value (producing < 2).
        var migratedDefinitionId1 = Guid.NewGuid();
        var migratedVersionId1 = Guid.NewGuid();
        var migratedDefinitionId2 = Guid.NewGuid();
        var migratedVersionId2 = Guid.NewGuid();
        var orphanDefinitionId = Guid.NewGuid();
        var orphanVersionId = Guid.NewGuid();

        var migratedSource1 = SourceValue(
            Guid.NewGuid(),
            migratedDefinitionId1,
            valueText: "has-twin-1"
        );
        var migratedTarget1 = TargetValue(
            migratedSource1.Id,
            migratedDefinitionId1,
            migratedVersionId1,
            valueText: "has-twin-1"
        );
        var migratedSource2 = SourceValue(
            Guid.NewGuid(),
            migratedDefinitionId2,
            valueText: "has-twin-2"
        );
        var migratedTarget2 = TargetValue(
            migratedSource2.Id,
            migratedDefinitionId2,
            migratedVersionId2,
            valueText: "has-twin-2"
        );
        // orphanSource's definition only has a Draft version -- D15's "resolves to an
        // existing FieldDefinition" gate (Published-twin check) must exclude it from
        // the filtered set entirely, so its absence from the target side does not
        // register as a parity failure for the rest of the dataset.
        var orphanSource = SourceValue(Guid.NewGuid(), orphanDefinitionId, valueText: "no-twin");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<CustomFieldValue>(
                    new[] { migratedSource1, migratedSource2, orphanSource }
                )
            );
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValue>(
                    new[] { migratedTarget1, migratedTarget2 }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(migratedVersionId1, migratedDefinitionId1, CustomFieldValueType.Text),
                    Version(migratedVersionId2, migratedDefinitionId2, CustomFieldValueType.Text),
                    Version(
                        orphanVersionId,
                        orphanDefinitionId,
                        CustomFieldValueType.Text,
                        FieldVersionStatus.Draft
                    ),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(2); // orphanSource excluded, both real rows included
        result.Value.TargetValueCount.Should().Be(2);
        result.Value.RowSetParity.Should().BeTrue();
        // Step 1.4 final-review Fix 1 (Problem A): the exclusion must be visible even
        // though the filtered parity check above is green -- an operator reading only
        // FilteredSourceValueCount/TargetValueCount/RowSetParity would otherwise have
        // no way to tell "nothing to migrate" apart from "1 real row is silently
        // excluded from the safety net and would read back null under cutover".
        result.Value.UnfilteredSourceValueCount.Should().Be(3);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldExcludeBlankOrWhitespaceOnlySourceValueText_FromSelectWithNonBlankSourceCount()
    {
        // The handler's own short-circuit: `!isSelect || string.IsNullOrWhiteSpace(source.ValueText)`.
        // A Select target row whose source ValueText is blank/whitespace-only must not
        // be counted in the SelectValuesWithNonBlankSource denominator at all -- it's a
        // cleared value, not a genuinely-unresolved one.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "   ");
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "   ",
            valueOptionId: null
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SelectValuesWithNonBlankSource.Should().Be(0);
        result.Value.ValueOptionIdNonNullRate.Should().Be(1.0);
    }

    [Fact]
    public async Task Handle_ShouldComputeValueOptionIdNonNullRate_ForAMixOfResolvedAndUnresolvedSelectValues()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var optionId1 = Guid.NewGuid();
        var optionId2 = Guid.NewGuid();

        var resolved1Id = Guid.NewGuid();
        var resolved2Id = Guid.NewGuid();
        var unresolvedId = Guid.NewGuid();

        var sources = new List<CustomFieldValue>
        {
            SourceValue(resolved1Id, definitionId, valueText: "Small"),
            SourceValue(resolved2Id, definitionId, valueText: "Medium"),
            // Unresolved: the label match failed at write time (D14), but the value
            // itself is NOT blank/cleared -- it belongs in the denominator.
            SourceValue(unresolvedId, definitionId, valueText: "Large"),
        };
        var targets = new List<EntityFieldValue>
        {
            TargetValue(
                resolved1Id,
                definitionId,
                versionId,
                valueText: "Small",
                valueOptionId: optionId1
            ),
            TargetValue(
                resolved2Id,
                definitionId,
                versionId,
                valueText: "Medium",
                valueOptionId: optionId2
            ),
            TargetValue(
                unresolvedId,
                definitionId,
                versionId,
                valueText: "Large",
                valueOptionId: null
            ),
        };

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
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

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SelectValuesWithNonBlankSource.Should().Be(3);
        result.Value.SelectValuesWithResolvedOptionId.Should().Be(2);
        result.Value.ValueOptionIdNonNullRate.Should().Be(2.0 / 3.0);
    }

    [Fact]
    public async Task Handle_ShouldDetectLabelMismatch_ViaOrdinalCaseSensitiveComparison()
    {
        // The exact collation-trap concern this plan has repeatedly guarded against
        // elsewhere: "Medium" vs "medium" differ ONLY in case. If the implementation
        // ever fell back to a case-insensitive (or SQL-collation) comparison, this
        // would NOT register as a mismatch and the test would fail to catch it.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "medium");
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "medium",
            valueOptionId: optionId
        );
        var option = Option(optionId, versionId, labelEn: "Medium");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new[] { option }));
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

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.LabelRoundTripMismatches.Should().Be(1);
        result
            .Value.LabelRoundTripMismatchSourceIds.Should()
            .ContainSingle()
            .Which.Should()
            .Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportExactly1_0_ForValueOptionIdNonNullRate_WhenSourceSetHasZeroSelectValues()
    {
        var definitionId = Guid.NewGuid();
        var textVersionId = Guid.NewGuid();
        var numberVersionId = Guid.NewGuid();
        var booleanVersionId = Guid.NewGuid();
        var dateVersionId = Guid.NewGuid();

        var textId = Guid.NewGuid();
        var numberId = Guid.NewGuid();
        var booleanId = Guid.NewGuid();
        var dateId = Guid.NewGuid();

        var sources = new List<CustomFieldValue>
        {
            SourceValue(textId, definitionId, valueText: "some text"),
            SourceValue(numberId, definitionId, valueText: null),
            SourceValue(booleanId, definitionId, valueText: null),
            SourceValue(dateId, definitionId, valueText: null),
        };
        var targets = new List<EntityFieldValue>
        {
            TargetValue(textId, definitionId, textVersionId, valueText: "some text"),
            TargetValue(numberId, definitionId, numberVersionId),
            TargetValue(booleanId, definitionId, booleanVersionId),
            TargetValue(dateId, definitionId, dateVersionId),
        };

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(textVersionId, definitionId, CustomFieldValueType.Text),
                    Version(numberVersionId, definitionId, CustomFieldValueType.Number),
                    Version(booleanVersionId, definitionId, CustomFieldValueType.Boolean),
                    Version(dateVersionId, definitionId, CustomFieldValueType.Date),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.SelectValuesWithNonBlankSource.Should().Be(0);
        result.Value.ValueOptionIdNonNullRate.Should().Be(1.0); // not 0.0, not NaN
    }

    [Fact]
    public async Task Handle_ShouldClassifySelectByTheTargetRowsOwnFieldVersionId_NotTheDefinitionsCurrentPublishedVersion()
    {
        // definitionId has TWO versions: an older Text-typed one (now Deprecated, no
        // longer "the" Published version) and a newer Select-typed one that IS
        // currently Published. The target row under test stamps the OLDER
        // (Deprecated, Text) FieldVersionId -- exactly the historical-value case the
        // handler's own doc comment calls out ("a Published field version remains
        // interpretable for historical values even after a newer version supersedes
        // it"). A naive implementation that re-derived "the" Published version for
        // the owning definition instead of keying strictly off the target row's own
        // FieldVersionId would wrongly classify this row as Select (via the newer
        // version's ValueType) and count it in the denominator; the correct
        // implementation must not.
        var definitionId = Guid.NewGuid();
        var oldTextVersionId = Guid.NewGuid();
        var currentSelectVersionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "legacy free text");
        var target = TargetValue(
            valueId,
            definitionId,
            oldTextVersionId,
            valueText: "legacy free text",
            valueOptionId: null
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(
                        oldTextVersionId,
                        definitionId,
                        CustomFieldValueType.Text,
                        FieldVersionStatus.Deprecated
                    ),
                    Version(
                        currentSelectVersionId,
                        definitionId,
                        CustomFieldValueType.Select,
                        FieldVersionStatus.Published
                    ),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Filtered-source gate only needs ANY Published version for the definition
        // (which currentSelectVersionId satisfies), so the row is still in scope --
        // the point under test is purely the per-row ValueType classification below.
        result.Value.FilteredSourceValueCount.Should().Be(1);
        result.Value.SelectValuesWithNonBlankSource.Should().Be(0); // correctly classified as Text, not Select
        result.Value.ValueOptionIdNonNullRate.Should().Be(1.0);
    }

    [Fact]
    public async Task Handle_ShouldFilterByEntityType_WhenProvided()
    {
        // Two entity types' worth of source/target rows seeded; requesting one
        // entityTypeKey must only count/compare that type's rows.
        _entityTypes
            .Get("communication.message-template")
            .Returns(
                new EntityTypeItem(
                    "communication.message-template",
                    "Communication",
                    "Message Template",
                    "قالب رسالة",
                    "message-templates"
                )
            );
        var matchingDefinitionId = Guid.NewGuid();
        var matchingVersionId = Guid.NewGuid();
        var otherDefinitionId = Guid.NewGuid();
        var otherVersionId = Guid.NewGuid();

        var matchingSource = SourceValue(
            Guid.NewGuid(),
            matchingDefinitionId,
            valueText: "v",
            entityTypeKey: "communication.message-template"
        );
        var matchingTarget = TargetValue(
            matchingSource.Id,
            matchingDefinitionId,
            matchingVersionId,
            valueText: "v",
            entityTypeKey: "communication.message-template"
        );
        var otherSource = SourceValue(
            Guid.NewGuid(),
            otherDefinitionId,
            valueText: "v",
            entityTypeKey: "party.person"
        );
        var otherTarget = TargetValue(
            otherSource.Id,
            otherDefinitionId,
            otherVersionId,
            valueText: "v",
            entityTypeKey: "party.person"
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<CustomFieldValue>(new[] { matchingSource, otherSource })
            );
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValue>(new[] { matchingTarget, otherTarget })
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(matchingVersionId, matchingDefinitionId, CustomFieldValueType.Text),
                    Version(otherVersionId, otherDefinitionId, CustomFieldValueType.Text),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery("communication.message-template"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(1);
        result.Value.TargetValueCount.Should().Be(1);
        result.Value.RowSetParity.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_WhenTextValueDiffersBetweenShapes()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sourceId = Guid.NewGuid();

        // Same row id, source ValueText "old" vs target ValueText "new".
        var source = SourceValue(sourceId, definitionId, valueText: "old");
        var target = TargetValue(sourceId, definitionId, versionId, valueText: "new");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(sourceId);
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_ForAFileValue_WhenOnlyTheTargetPairDiverges()
    {
        // Wave 3.4 blocker phase (finding P3): File/Image/EntityReference/UserReference
        // store their ENTIRE value in ValueTargetEntityTypeKey/ValueTargetEntityId --
        // every other Value* column is null on both sides. Before the fix, scalarsMatch
        // never looked at that pair, so a File value whose CustomFieldValue row points
        // at one media file while its EntityFieldValue twin points at a DIFFERENT one
        // had all compared columns null==null and reported Clean. This is exactly the
        // divergence the reconcile report exists to catch.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var mediaFileA = Guid.NewGuid();
        var mediaFileB = Guid.NewGuid();

        var source = SourceValue(
            valueId,
            definitionId,
            valueTargetEntityTypeKey: "media.file",
            valueTargetEntityId: mediaFileA
        );
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueTargetEntityTypeKey: "media.file",
            valueTargetEntityId: mediaFileB
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.File),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_ForACurrencyValue_WhenOnlyTheCurrencyCodeDiverges()
    {
        // Same gap, different stale column: ValueCurrencyCode (Wave 3.3 Task A) was
        // never added to the hand-enumerated comparison either. ValueNumber (the
        // amount) matches on both sides here -- only the currency code drifted -- so a
        // check that omits ValueCurrencyCode would report Clean for a value that
        // changed units entirely (e.g. USD 10 vs EGP 10 are not the same value).
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueNumber: 10m, valueCurrencyCode: "USD");
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueNumber: 10m,
            valueCurrencyCode: "EGP"
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Currency),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportNoScalarMismatch_WhenAllValueTypesMatchAcrossShapes()
    {
        // One row per value type (Text/Number/Boolean/Date/Select), source and
        // target scalars identical -- confirms the comparison covers all 4 non-
        // Select columns, not just the pre-existing Select label check.
        var definitionId = Guid.NewGuid();
        var textVersionId = Guid.NewGuid();
        var numberVersionId = Guid.NewGuid();
        var booleanVersionId = Guid.NewGuid();
        var dateVersionId = Guid.NewGuid();
        var selectVersionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();

        var textId = Guid.NewGuid();
        var numberId = Guid.NewGuid();
        var booleanId = Guid.NewGuid();
        var dateId = Guid.NewGuid();
        var selectId = Guid.NewGuid();

        var date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var sources = new List<CustomFieldValue>
        {
            SourceValue(textId, definitionId, valueText: "some text"),
            SourceValue(numberId, definitionId, valueNumber: 42m),
            SourceValue(booleanId, definitionId, valueBoolean: true),
            SourceValue(dateId, definitionId, valueDate: date),
            SourceValue(selectId, definitionId, valueText: "Medium"),
        };
        var targets = new List<EntityFieldValue>
        {
            TargetValue(textId, definitionId, textVersionId, valueText: "some text"),
            TargetValue(numberId, definitionId, numberVersionId, valueNumber: 42m),
            TargetValue(booleanId, definitionId, booleanVersionId, valueBoolean: true),
            TargetValue(dateId, definitionId, dateVersionId, valueDate: date),
            TargetValue(
                selectId,
                definitionId,
                selectVersionId,
                valueText: "Medium",
                valueOptionId: optionId
            ),
        };
        var option = Option(optionId, selectVersionId, labelEn: "Medium");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new[] { option }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(textVersionId, definitionId, CustomFieldValueType.Text),
                    Version(numberVersionId, definitionId, CustomFieldValueType.Number),
                    Version(booleanVersionId, definitionId, CustomFieldValueType.Boolean),
                    Version(dateVersionId, definitionId, CustomFieldValueType.Date),
                    Version(selectVersionId, definitionId, CustomFieldValueType.Select),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeKeyIsNotRegistered()
    {
        // Step 1.4 final-review Fix 1 (Problem B): a typo'd/unregistered entityTypeKey
        // previously fell straight through to an empty 0/0/RowSetParity:true report --
        // a perfect green for an entity type that doesn't exist. Must now be rejected
        // up front, same as every other CustomFields handler's entity-type gate.
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery("bogus.type"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        _customFieldValues.DidNotReceive().AsNoTrackingIgnoreFilters();
    }

    [Fact]
    public async Task Handle_ShouldReportJoinKeyMismatch_WhenTargetRowsTenantIdDriftsFromSource()
    {
        // Step 1.4 final-review Fix 1 (Problem C): source/target are paired by Id
        // alone above -- this proves a drifted TenantId on an otherwise scalar-
        // identical twin row is caught independently, since a real cutover read
        // filters by TenantId and would never see this row for the tenant whose
        // data actually drifted.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var sourceTenantId = Guid.NewGuid();
        var driftedTenantId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "v");
        source.TenantId = sourceTenantId;
        var target = TargetValue(valueId, definitionId, versionId, valueText: "v");
        target.TenantId = driftedTenantId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Scalar payload (ValueText) matches -- row-set parity and scalar parity
        // alone would both show green for this pair.
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(1);
        result.Value.JoinKeyMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_ForASelectRow_WhenValueTextDriftsButResolvedLabelStillMatches()
    {
        // Step 1.4 final-review Fix 3: the scalar-equality check previously excluded
        // Select rows entirely (gated by `if (!isSelect)`), relying solely on the
        // label round-trip check (source.ValueText vs the resolved FieldOption's
        // label). The live cutover read (ExtractScalar) reads Select's scalar
        // straight from target.ValueText, never through ValueOptionId -- so a target
        // row whose ValueText itself has drifted, while ValueOptionId still happens
        // to resolve to a label that matches the ORIGINAL source text, must now be
        // caught by the scalar check even though the label check alone would miss it.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var optionId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "Medium");
        // target.ValueText drifted to "High", but ValueOptionId still resolves to an
        // option labeled "Medium" -- the label round-trip check alone would see this
        // as a match (source "Medium" == resolved label "Medium").
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "High",
            valueOptionId: optionId
        );
        var option = Option(optionId, versionId, labelEn: "Medium");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new[] { option }));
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

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // The label round-trip check alone would report zero mismatches here --
        // proving why Fix 3 was needed.
        result.Value.LabelRoundTripMismatches.Should().Be(0);
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldScopeByTenant_WhenTenantIdProvided_AndStillIncludeGlobalRows()
    {
        // Step 1.4 final-review Fix 4: the cutover flag being gated is per-tenant, so
        // an operator's pre-flight check needs a per-tenant view. TenantId == null
        // (global/inherited) rows must still be included alongside the requested
        // tenant's own rows -- the same tenant-scoped-OR-global convention used
        // throughout this module -- while a genuinely different tenant's rows must
        // be excluded.
        var requestedTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        var requestedTenantSource = SourceValue(Guid.NewGuid(), definitionId, valueText: "v");
        requestedTenantSource.TenantId = requestedTenantId;
        var requestedTenantTarget = TargetValue(
            requestedTenantSource.Id,
            definitionId,
            versionId,
            valueText: "v"
        );
        requestedTenantTarget.TenantId = requestedTenantId;
        var globalSource = SourceValue(Guid.NewGuid(), definitionId, valueText: "g");
        globalSource.TenantId = null;
        var globalTarget = TargetValue(globalSource.Id, definitionId, versionId, valueText: "g");
        globalTarget.TenantId = null;
        var otherTenantSource = SourceValue(Guid.NewGuid(), definitionId, valueText: "o");
        otherTenantSource.TenantId = otherTenantId;
        var otherTenantTarget = TargetValue(
            otherTenantSource.Id,
            definitionId,
            versionId,
            valueText: "o"
        );
        otherTenantTarget.TenantId = otherTenantId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<CustomFieldValue>(
                    new[] { requestedTenantSource, globalSource, otherTenantSource }
                )
            );
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValue>(
                    new[] { requestedTenantTarget, globalTarget, otherTenantTarget }
                )
            );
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
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: null, TenantId: requestedTenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // requestedTenant's own row + the global row, NOT otherTenant's row.
        result.Value.FilteredSourceValueCount.Should().Be(2);
        result.Value.TargetValueCount.Should().Be(2);
        result.Value.RowSetParity.Should().BeTrue();
    }

    // --- Task 4: DropReadinessVerdict / BlockingReasons -------------------
    //
    // R3: a green (Clean) verdict is read by an operator as permission to run
    // an irreversible DROP COLUMN migration. Cases below (especially the
    // unscoped and empty-scope ones) are the load-bearing guards that make a
    // false-green impossible -- see this handler's own R3 comment above the
    // ReconciliationReport construction site.

    [Fact]
    public async Task Verdict_IsClean_WhenAllConditionsMetOnAScopedNonEmptyReport()
    {
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();

        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        source.TenantId = tenantId;
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        target.TenantId = tenantId;
        target.OwnerEntityId = ownerEntityId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Clean);
        result.Value.BlockingReasons.Should().BeEmpty();
    }

    [Fact]
    public async Task Verdict_IsBlocked_AndNamesTheFailingCondition_WhenScalarMismatchesExist()
    {
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();

        // Otherwise identical to the Clean case above -- only ValueText drifts.
        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "old",
            entityTypeKey: entityTypeKey
        );
        source.TenantId = tenantId;
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "new",
            entityTypeKey: entityTypeKey
        );
        target.TenantId = tenantId;
        target.OwnerEntityId = ownerEntityId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        result
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("scalar", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Verdict_IsNotAssessable_OnAnUnscopedReport_EvenWhenEveryConditionPasses()
    {
        // Identical underlying data to the Clean case -- every one of the four
        // conditions genuinely passes. The only difference is the query itself
        // carries neither EntityTypeKey nor TenantId. A naive all-four-pass
        // check would report Clean here; that is exactly the false-green R3
        // exists to prevent, because this report aggregates every entity type
        // and every tenant and proves nothing about any one of them.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "v");
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(valueId, definitionId, versionId, valueText: "v");
        target.OwnerEntityId = ownerEntityId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.NotAssessable);
        result.Value.BlockingReasons.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Verdict_IsNotAssessable_OnAnEmptyScope_EvenThoughAllConditionsTriviallyHold()
    {
        // Scoped to a single entity type AND tenant, but the scope contains zero
        // source rows -- the constructor's default empty-list repository setup
        // already covers this; no override needed beyond the entity-type lookup.
        // All four conditions hold vacuously (0 == 0, 0 mismatches of nothing),
        // which is exactly why this case must be forced to NotAssessable rather
        // than trusted as a real Clean result.
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.UnfilteredSourceValueCount.Should().Be(0);
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.NotAssessable);
        result.Value.BlockingReasons.Should().NotBeEmpty();
    }

    [Fact]
    public async Task BlockingReasons_ListsEveryFailingCondition_NotOnlyTheFirst()
    {
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var goodDefinitionId = Guid.NewGuid();
        var goodVersionId = Guid.NewGuid();
        var orphanDefinitionId = Guid.NewGuid();
        var orphanVersionId = Guid.NewGuid();

        // 1. Source with no matching target row at all -- drives row-set parity
        //    to fail (filtered source outnumbers target).
        var noTargetSource = SourceValue(
            Guid.NewGuid(),
            goodDefinitionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        noTargetSource.TenantId = tenantId;

        // 2. Matching pair, join keys agree (OwnerEntityId synced), scalar values
        //    differ -- drives the scalar-mismatch condition.
        var scalarOwnerId = Guid.NewGuid();
        var scalarValueId = Guid.NewGuid();
        var scalarMismatchSource = SourceValue(
            scalarValueId,
            goodDefinitionId,
            valueText: "old",
            entityTypeKey: entityTypeKey
        );
        scalarMismatchSource.TenantId = tenantId;
        scalarMismatchSource.OwnerEntityId = scalarOwnerId;
        var scalarMismatchTarget = TargetValue(
            scalarValueId,
            goodDefinitionId,
            goodVersionId,
            valueText: "new",
            entityTypeKey: entityTypeKey
        );
        scalarMismatchTarget.TenantId = tenantId;
        scalarMismatchTarget.OwnerEntityId = scalarOwnerId;

        // 3. Source whose definition only has a Draft version -- drives the
        //    no-definition-twin exclusion condition.
        var orphanSource = SourceValue(
            Guid.NewGuid(),
            orphanDefinitionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        orphanSource.TenantId = tenantId;

        // 4. Matching pair, scalar values agree, OwnerEntityId left as its own
        //    independently-generated value (helper default) -- drives the
        //    join-key-mismatch condition without touching the scoping keys
        //    (EntityTypeKey/TenantId), which would otherwise just filter the
        //    row out instead of surfacing it as a mismatch.
        var joinKeyValueId = Guid.NewGuid();
        var joinKeyMismatchSource = SourceValue(
            joinKeyValueId,
            goodDefinitionId,
            valueText: "same",
            entityTypeKey: entityTypeKey
        );
        joinKeyMismatchSource.TenantId = tenantId;
        var joinKeyMismatchTarget = TargetValue(
            joinKeyValueId,
            goodDefinitionId,
            goodVersionId,
            valueText: "same",
            entityTypeKey: entityTypeKey
        );
        joinKeyMismatchTarget.TenantId = tenantId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<CustomFieldValue>(
                    new[]
                    {
                        noTargetSource,
                        scalarMismatchSource,
                        orphanSource,
                        joinKeyMismatchSource,
                    }
                )
            );
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValue>(
                    new[] { scalarMismatchTarget, joinKeyMismatchTarget }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(goodVersionId, goodDefinitionId, CustomFieldValueType.Text),
                    Version(
                        orphanVersionId,
                        orphanDefinitionId,
                        CustomFieldValueType.Text,
                        FieldVersionStatus.Draft
                    ),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowSetParity.Should().BeFalse();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(1);
        result.Value.JoinKeyMismatches.Should().Be(1);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        // One reason per failing condition -- not just the first one found.
        result.Value.BlockingReasons.Should().HaveCount(4);
    }

    // --- Fix round 1 (adversarial review): C1 and C2 -----------------------

    [Fact]
    public async Task Verdict_IsNotClean_WhenSourceAndTargetRowSetsAreCompletelyDisjoint_DespiteEqualCounts()
    {
        // C1 repro shape, verbatim per the reviewer: equal cardinalities, EMPTY id
        // intersection. filteredSource.Count == targetValues.Count (2 == 2) is not
        // the same claim as "every row round-tripped" -- the comparison loop only
        // walks the Id INTERSECTION, so a symmetric miss (source rows never
        // dual-written, plus an equal number of unrelated orphan target rows)
        // cancels out and was invisible to every one of the four conditions,
        // reporting RowSetParity: true / Verdict: Clean on data where ZERO source
        // rows had a twin.
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        // Two source rows never dual-written...
        var missingSource1 = SourceValue(
            Guid.NewGuid(),
            definitionId,
            valueText: "v1",
            entityTypeKey: entityTypeKey
        );
        missingSource1.TenantId = tenantId;
        var missingSource2 = SourceValue(
            Guid.NewGuid(),
            definitionId,
            valueText: "v2",
            entityTypeKey: entityTypeKey
        );
        missingSource2.TenantId = tenantId;

        // ...and two UNRELATED orphan target rows (different ids entirely) -- same count.
        var orphanTarget1 = TargetValue(
            Guid.NewGuid(),
            definitionId,
            versionId,
            valueText: "o1",
            entityTypeKey: entityTypeKey
        );
        orphanTarget1.TenantId = tenantId;
        var orphanTarget2 = TargetValue(
            Guid.NewGuid(),
            definitionId,
            versionId,
            valueText: "o2",
            entityTypeKey: entityTypeKey
        );
        orphanTarget2.TenantId = tenantId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<CustomFieldValue>(new[] { missingSource1, missingSource2 })
            );
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValue>(new[] { orphanTarget1, orphanTarget2 })
            );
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
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(2);
        result.Value.TargetValueCount.Should().Be(2);
        // The load-bearing assertions: equal counts must not be read as parity, and
        // a report built entirely from disjoint row sets must never be Clean.
        result.Value.RowSetParity.Should().BeFalse();
        result.Value.Verdict.Should().NotBe(DropReadinessVerdict.Clean);
        result.Value.BlockingReasons.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Verdict_IsNotClean_WhenRequestedTenantIdMatchesNoRow_ButConsistentGlobalRowsExist()
    {
        // C2 repro, verbatim per the reviewer: a mistyped/nonexistent TenantId still
        // admits every global (TenantId == null) row through the "== tenantId ||
        // == null" filter. If those global rows are internally consistent, every one
        // of the four conditions passes and Unfiltered > 0 purely from rows that say
        // nothing about THIS tenant -- so the plain zero-rows emptiness check never
        // fires either. A "perfect green" for a tenant that appears nowhere in the
        // data -- the same bug class already guarded for EntityTypeKey.
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        // Matches no row anywhere -- simulates a mistyped/nonexistent tenant id.
        var tenantIdMatchingNoRow = Guid.NewGuid();

        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();

        // Global rows only (TenantId == null) -- internally consistent, no drift.
        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "v",
            entityTypeKey: entityTypeKey
        );
        target.OwnerEntityId = ownerEntityId;

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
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
            new ReconcileEntityFieldValuesQuery(
                EntityTypeKey: entityTypeKey,
                TenantId: tenantIdMatchingNoRow
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Every underlying condition genuinely passes (the global rows agree with
        // each other) -- the load-bearing assertion is that this must not read as
        // Clean for a tenant with zero rows of its own.
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.NotAssessable);
        result.Value.BlockingReasons.Should().NotBeEmpty();
    }

    // --- Fix round 3: R3 (LabelRoundTripMismatches becomes a blocking condition) --

    [Fact]
    public async Task Verdict_IsBlocked_WhenLabelRoundTripMismatchExists_EvenThoughEveryOtherConditionPasses()
    {
        // R3 (fix round 3, MY RULING per the coordinator): LabelRoundTripMismatches
        // is a genuine mismatch count, not a measured baseline like
        // ValueOptionIdNonNullRate (which stays deliberately ungated, ruling D15).
        // Step 1.5 Part B's whole purpose is dropping CustomField.Options -- label
        // round-trip is the evidence those options' text actually survived the
        // move. A report with a real label mismatch and every OTHER condition
        // clean must not be Clean.
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();

        // Scalars match exactly ("medium" == "medium" on both shapes) -- only the
        // RESOLVED OPTION's label differs from the source text ("Medium" vs
        // "medium"), the same ordinal collation-trap scenario as
        // Handle_ShouldDetectLabelMismatch_ViaOrdinalCaseSensitiveComparison above,
        // but wired here for a scoped, joined, twin-backed Clean-vs-Blocked
        // assertion instead.
        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "medium",
            entityTypeKey: entityTypeKey
        );
        source.TenantId = tenantId;
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "medium",
            valueOptionId: optionId,
            entityTypeKey: entityTypeKey
        );
        target.TenantId = tenantId;
        target.OwnerEntityId = ownerEntityId;
        var option = Option(optionId, versionId, labelEn: "Medium");

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new[] { option }));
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

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Every OTHER condition genuinely clean -- isolates the label check as the
        // sole cause of the non-Clean verdict.
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.LabelRoundTripMismatches.Should().Be(1);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        result
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("label", StringComparison.OrdinalIgnoreCase));
    }

    // --- Wave 3.1 Task 9 (ruling R4): Gap A -- scalarsMatch widened to all 7 ---
    // columns (ValueDateOnly/ValueTimeZoneId/ValueLongText added, R6/R7/R8) -----

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_WhenValueDateOnlyDiffersBetweenShapes()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueDateOnly: new DateOnly(2026, 1, 1));
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueDateOnly: new DateOnly(2026, 1, 2)
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Date),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_WhenValueTimeZoneIdDiffersBetweenShapes()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var instant = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

        var source = SourceValue(
            valueId,
            definitionId,
            valueDate: instant,
            valueTimeZoneId: "Africa/Cairo"
        );
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueDate: instant,
            valueTimeZoneId: "America/New_York"
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.DateTime),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_WhenValueLongTextDiffersBetweenShapes()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueLongText: "the original long text");
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueLongText: "a drifted long text"
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.LongText),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportNoScalarMismatch_WhenDateTimeAndLongTextValuesGenuinelyMatchAcrossShapes()
    {
        // Positive control for the widened comparison: genuinely-equal values on
        // all 3 new columns must NOT be flagged, the same way the pre-existing
        // Handle_ShouldReportNoScalarMismatch_WhenAllValueTypesMatchAcrossShapes
        // test proves for the original 4.
        var definitionId = Guid.NewGuid();
        var dateTimeVersionId = Guid.NewGuid();
        var longTextVersionId = Guid.NewGuid();
        var dateTimeId = Guid.NewGuid();
        var longTextId = Guid.NewGuid();
        var instant = new DateTime(2026, 3, 1, 8, 30, 0, DateTimeKind.Utc);

        var sources = new List<CustomFieldValue>
        {
            SourceValue(
                dateTimeId,
                definitionId,
                valueDate: instant,
                valueTimeZoneId: "Africa/Cairo"
            ),
            SourceValue(longTextId, definitionId, valueLongText: "identical long text"),
        };
        var targets = new List<EntityFieldValue>
        {
            TargetValue(
                dateTimeId,
                definitionId,
                dateTimeVersionId,
                valueDate: instant,
                valueTimeZoneId: "Africa/Cairo"
            ),
            TargetValue(
                longTextId,
                definitionId,
                longTextVersionId,
                valueLongText: "identical long text"
            ),
        };

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(dateTimeVersionId, definitionId, CustomFieldValueType.DateTime),
                    Version(longTextVersionId, definitionId, CustomFieldValueType.LongText),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportNoScalarMismatch_ForAnUnmigratedDateRow_WhenBothShapesShareNullValueDateOnlyAndMatchingValueDateResidue()
    {
        // The Date transition-window decision (Task 6, ruling R6), pinned: an
        // existing Date row that the separate, re-runnable data-move command has
        // not reached yet has ValueDateOnly null and ValueDate populated on BOTH
        // tables -- dual-write always writes both tables identically -- so this is
        // the expected transitional state, NOT drift, and must not block. A
        // regression that instead flagged "ValueDateOnly is null" as its own
        // per-side failure (rather than a genuine cross-table `==` comparison)
        // would report a mismatch here and Block the verdict on virtually every
        // Date row in every environment.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var residue = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var source = SourceValue(valueId, definitionId, valueDate: residue, valueDateOnly: null);
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueDate: residue,
            valueDateOnly: null
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Date),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.ScalarMismatchSourceIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldReportScalarMismatch_ForADateRow_WhenTheDataMoveCommandHasConvertedOnlyOneShape()
    {
        // Contrast case for the test above: the ONE real risk window R6/Task 6
        // names -- the data-move command processes CustomFieldValue and
        // EntityFieldValue as two independent passes within a single run, so a
        // report pulled mid-run (or against a permanently-failed partial run) can
        // observe one table converted and the other not. That is a genuine
        // cross-table difference and must be caught, not waved through as
        // "transitional" -- the transitional-state exemption only covers the
        // SYMMETRIC (both-null) case pinned above.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var residue = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // Source not yet moved; target already converted by an in-flight run.
        var source = SourceValue(valueId, definitionId, valueDate: residue, valueDateOnly: null);
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueDate: residue,
            valueDateOnly: new DateOnly(2026, 1, 1)
        );

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.Date),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(1);
        result.Value.ScalarMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
    }

    // --- Wave 3.1 Task 9 (ruling R4): Gap B -- MultiSelect child-row coverage ---

    [Fact]
    public async Task Handle_ShouldReportMultiSelectChildLabelMismatch_WhenAChildRowIsMissingForASelectedLabel()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();
        var blueOptionId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "Red\nBlue");
        var target = TargetValue(valueId, definitionId, versionId, valueText: "Red\nBlue");
        // The dual-write lost "Blue" -- only the "Red" child row was created.
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 0, tenantId: target.TenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childRed }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[]
                    {
                        Option(redOptionId, versionId, "Red"),
                        Option(blueOptionId, versionId, "Blue"),
                    }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MultiSelectChildLabelMismatches.Should().Be(1);
        result
            .Value.MultiSelectChildLabelMismatchSourceIds.Should()
            .ContainSingle()
            .Which.Should()
            .Be(valueId);
        result.Value.MultiSelectChildTenantMismatches.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportNoMultiSelectChildLabelMismatch_WhenChildRowsExactlyMatchSourceValueTextInOrder()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();
        var blueOptionId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "Red\nBlue");
        var target = TargetValue(valueId, definitionId, versionId, valueText: "Red\nBlue");
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 0, tenantId: target.TenantId);
        var childBlue = ChildOption(valueId, blueOptionId, sortOrder: 1, tenantId: target.TenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childRed, childBlue })
            );
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[]
                    {
                        Option(redOptionId, versionId, "Red"),
                        Option(blueOptionId, versionId, "Blue"),
                    }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MultiSelectChildLabelMismatches.Should().Be(0);
        result.Value.MultiSelectChildTenantMismatches.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportMultiSelectChildLabelMismatch_WhenChildRowOrderDiffersFromSourceValueTextOrder()
    {
        // Same SET of options as the source ValueText, wrong ORDER -- R5 requires
        // byte-identical serialisation order, so a reorder between the child rows
        // and ValueText is real drift, not noise a set-based comparison would miss.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();
        var blueOptionId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "Red\nBlue");
        var target = TargetValue(valueId, definitionId, versionId, valueText: "Red\nBlue");
        // Child rows carry Blue first, Red second -- the reverse of ValueText's order.
        var childBlue = ChildOption(valueId, blueOptionId, sortOrder: 0, tenantId: target.TenantId);
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 1, tenantId: target.TenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childBlue, childRed })
            );
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[]
                    {
                        Option(redOptionId, versionId, "Red"),
                        Option(blueOptionId, versionId, "Blue"),
                    }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MultiSelectChildLabelMismatches.Should().Be(1);
        result
            .Value.MultiSelectChildLabelMismatchSourceIds.Should()
            .ContainSingle()
            .Which.Should()
            .Be(valueId);
    }

    [Fact]
    public async Task Handle_ShouldReportMultiSelectChildTenantMismatch_WhenAChildRowsTenantIdDriftsFromItsParent()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();
        var blueOptionId = Guid.NewGuid();
        var parentTenantId = Guid.NewGuid();
        var driftedTenantId = Guid.NewGuid();

        var source = SourceValue(valueId, definitionId, valueText: "Red\nBlue");
        var target = TargetValue(valueId, definitionId, versionId, valueText: "Red\nBlue");
        target.TenantId = parentTenantId;
        // The label/order round-trip is otherwise perfect -- only the child row's
        // OWN TenantId has drifted from its parent's, closing the gap R1 names.
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 0, tenantId: driftedTenantId);
        var childBlue = ChildOption(valueId, blueOptionId, sortOrder: 1, tenantId: parentTenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childRed, childBlue })
            );
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[]
                    {
                        Option(redOptionId, versionId, "Red"),
                        Option(blueOptionId, versionId, "Blue"),
                    }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MultiSelectChildTenantMismatches.Should().Be(1);
        result
            .Value.MultiSelectChildTenantMismatchSourceIds.Should()
            .ContainSingle()
            .Which.Should()
            .Be(valueId);
        // Isolates the tenant-mirror check as the sole cause -- the label/order
        // round-trip itself is unaffected by a child row's TenantId.
        result.Value.MultiSelectChildLabelMismatches.Should().Be(0);
    }

    [Fact]
    public async Task Verdict_IsBlocked_WhenMultiSelectChildLabelMismatchExists_EvenThoughEveryOtherConditionPasses()
    {
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();
        var blueOptionId = Guid.NewGuid();

        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "Red\nBlue",
            entityTypeKey: entityTypeKey
        );
        source.TenantId = tenantId;
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "Red\nBlue",
            entityTypeKey: entityTypeKey
        );
        target.TenantId = tenantId;
        target.OwnerEntityId = ownerEntityId;
        // "Blue" lost from the child table even though ValueText still carries it.
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 0, tenantId: tenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childRed }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[]
                    {
                        Option(redOptionId, versionId, "Red"),
                        Option(blueOptionId, versionId, "Blue"),
                    }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Every OTHER condition genuinely clean (ValueText matches on both sides,
        // so RowSetParity/ScalarMismatches/JoinKeyMismatches all pass) -- isolates
        // the child-row label check as the sole cause of the non-Clean verdict.
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.MultiSelectChildLabelMismatches.Should().Be(1);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        result
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("MultiSelect", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Verdict_IsBlocked_WhenMultiSelectChildTenantMismatchExists_EvenThoughEveryOtherConditionPasses()
    {
        const string entityTypeKey = "party.person";
        _entityTypes
            .Get(entityTypeKey)
            .Returns(new EntityTypeItem(entityTypeKey, "Party", "Person", "شخص", "party-people"));

        var tenantId = Guid.NewGuid();
        var driftedTenantId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var ownerEntityId = Guid.NewGuid();
        var redOptionId = Guid.NewGuid();

        var source = SourceValue(
            valueId,
            definitionId,
            valueText: "Red",
            entityTypeKey: entityTypeKey
        );
        source.TenantId = tenantId;
        source.OwnerEntityId = ownerEntityId;
        var target = TargetValue(
            valueId,
            definitionId,
            versionId,
            valueText: "Red",
            entityTypeKey: entityTypeKey
        );
        target.TenantId = tenantId;
        target.OwnerEntityId = ownerEntityId;
        var childRed = ChildOption(valueId, redOptionId, sortOrder: 0, tenantId: driftedTenantId);

        _customFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _entityFieldValueOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValueOption>(new[] { childRed }));
        _fieldOptions
            .AsNoTrackingIgnoreFilters()
            .Returns(
                new TestAsyncEnumerable<FieldOption>(
                    new[] { Option(redOptionId, versionId, "Red") }
                )
            );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    Version(versionId, definitionId, CustomFieldValueType.MultiSelect),
                }
            );

        var result = await _handler.Handle(
            new ReconcileEntityFieldValuesQuery(EntityTypeKey: entityTypeKey, TenantId: tenantId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowSetParity.Should().BeTrue();
        result.Value.ScalarMismatches.Should().Be(0);
        result.Value.SourceValuesExcludedNoDefinitionTwin.Should().Be(0);
        result.Value.JoinKeyMismatches.Should().Be(0);
        result.Value.MultiSelectChildLabelMismatches.Should().Be(0);
        result.Value.MultiSelectChildTenantMismatches.Should().Be(1);
        result.Value.Verdict.Should().Be(DropReadinessVerdict.Blocked);
        result
            .Value.BlockingReasons.Should()
            .Contain(r => r.Contains("tenant", StringComparison.OrdinalIgnoreCase));
    }
}
