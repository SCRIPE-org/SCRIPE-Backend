using CustomFields.Application.Queries;
using CustomFields.Application.Tests.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using FluentAssertions;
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
    private readonly ICustomFieldValueRepository _customFieldValues = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues = Substitute.For<IEntityFieldValueRepository>();
    private readonly IFieldOptionRepository _fieldOptions = Substitute.For<IFieldOptionRepository>();
    private readonly IFieldVersionRepository _fieldVersions = Substitute.For<IFieldVersionRepository>();
    private readonly ReconcileEntityFieldValuesQueryHandler _handler;

    public ReconcileEntityFieldValuesQueryHandlerTests()
    {
        _handler = new ReconcileEntityFieldValuesQueryHandler(
            _customFieldValues, _entityFieldValues, _fieldOptions, _fieldVersions);

        // Safe empty defaults so a test that only cares about one side of the
        // comparison doesn't have to wire up every repository explicitly.
        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new List<CustomFieldValue>()));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new List<EntityFieldValue>()));
        _fieldOptions.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new List<FieldOption>()));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>());
    }

    private static CustomFieldValue SourceValue(Guid id, Guid definitionId, string? valueText = null) =>
        new()
        {
            Id = id,
            CustomFieldId = definitionId,
            EntityTypeKey = "party.person",
            OwnerEntityId = Guid.NewGuid(),
            ValueText = valueText,
        };

    private static EntityFieldValue TargetValue(
        Guid id, Guid definitionId, Guid versionId, string? valueText = null, Guid? valueOptionId = null) =>
        new()
        {
            Id = id,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            EntityTypeKey = "party.person",
            OwnerEntityId = Guid.NewGuid(),
            ValueText = valueText,
            ValueOptionId = valueOptionId,
        };

    private static FieldVersion Version(
        Guid id, Guid definitionId, CustomFieldValueType type, FieldVersionStatus status = FieldVersionStatus.Published) =>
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

    [Fact]
    public async Task Handle_ShouldReportExactRowCountParity_WhenEveryFilteredSourceRowHasAMatchingTarget()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sources = Enumerable.Range(0, 3)
            .Select(_ => SourceValue(Guid.NewGuid(), definitionId, valueText: "v"))
            .ToList();
        var targets = sources
            .Select(s => TargetValue(s.Id, definitionId, versionId, valueText: s.ValueText))
            .ToList();
        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion> { Version(versionId, definitionId, CustomFieldValueType.Text) });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RowCountParity.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(3);
        result.Value.TargetValueCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_ShouldReportParityFailure_NotThrow_WhenFilteredSourceAndTargetCountsDiffer()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var sources = Enumerable.Range(0, 3)
            .Select(_ => SourceValue(Guid.NewGuid(), definitionId, valueText: "v"))
            .ToList();
        // Only 2 of the 3 filtered source rows have been migrated to the target side.
        var targets = sources.Take(2)
            .Select(s => TargetValue(s.Id, definitionId, versionId, valueText: s.ValueText))
            .ToList();
        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion> { Version(versionId, definitionId, CustomFieldValueType.Text) });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue(); // reported, never thrown
        result.Value.RowCountParity.Should().BeFalse();
        result.Value.FilteredSourceValueCount.Should().Be(3);
        result.Value.TargetValueCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldExcludeSourceValue_WhenItsDefinitionHasNoPublishedFieldVersionTwin()
    {
        var migratedDefinitionId = Guid.NewGuid();
        var migratedVersionId = Guid.NewGuid();
        var orphanDefinitionId = Guid.NewGuid();
        var orphanVersionId = Guid.NewGuid();

        var migratedSource = SourceValue(Guid.NewGuid(), migratedDefinitionId, valueText: "has-twin");
        var migratedTarget = TargetValue(migratedSource.Id, migratedDefinitionId, migratedVersionId, valueText: "has-twin");
        // orphanSource's definition only has a Draft version -- D15's "resolves to an
        // existing FieldDefinition" gate (Published-twin check) must exclude it from
        // the filtered set entirely, so its absence from the target side does not
        // register as a parity failure for the rest of the dataset.
        var orphanSource = SourceValue(Guid.NewGuid(), orphanDefinitionId, valueText: "no-twin");

        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { migratedSource, orphanSource }));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { migratedTarget }));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>
            {
                Version(migratedVersionId, migratedDefinitionId, CustomFieldValueType.Text),
                Version(orphanVersionId, orphanDefinitionId, CustomFieldValueType.Text, FieldVersionStatus.Draft),
            });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.FilteredSourceValueCount.Should().Be(1); // orphanSource excluded
        result.Value.TargetValueCount.Should().Be(1);
        result.Value.RowCountParity.Should().BeTrue();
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
            TargetValue(resolved1Id, definitionId, versionId, valueText: "Small", valueOptionId: optionId1),
            TargetValue(resolved2Id, definitionId, versionId, valueText: "Medium", valueOptionId: optionId2),
            TargetValue(unresolvedId, definitionId, versionId, valueText: "Large", valueOptionId: null),
        };

        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion> { Version(versionId, definitionId, CustomFieldValueType.Select) });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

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
        var target = TargetValue(valueId, definitionId, versionId, valueText: "medium", valueOptionId: optionId);
        var option = Option(optionId, versionId, labelEn: "Medium");

        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldOptions.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<FieldOption>(new[] { option }));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion> { Version(versionId, definitionId, CustomFieldValueType.Select) });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.LabelRoundTripMismatches.Should().Be(1);
        result.Value.LabelRoundTripMismatchSourceIds.Should().ContainSingle().Which.Should().Be(valueId);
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

        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(sources));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(targets));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>
            {
                Version(textVersionId, definitionId, CustomFieldValueType.Text),
                Version(numberVersionId, definitionId, CustomFieldValueType.Number),
                Version(booleanVersionId, definitionId, CustomFieldValueType.Boolean),
                Version(dateVersionId, definitionId, CustomFieldValueType.Date),
            });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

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
        var target = TargetValue(valueId, definitionId, oldTextVersionId, valueText: "legacy free text", valueOptionId: null);

        _customFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<CustomFieldValue>(new[] { source }));
        _entityFieldValues.AsNoTrackingIgnoreFilters()
            .Returns(new TestAsyncEnumerable<EntityFieldValue>(new[] { target }));
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>
            {
                Version(oldTextVersionId, definitionId, CustomFieldValueType.Text, FieldVersionStatus.Deprecated),
                Version(currentSelectVersionId, definitionId, CustomFieldValueType.Select, FieldVersionStatus.Published),
            });

        var result = await _handler.Handle(new ReconcileEntityFieldValuesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Filtered-source gate only needs ANY Published version for the definition
        // (which currentSelectVersionId satisfies), so the row is still in scope --
        // the point under test is purely the per-row ValueType classification below.
        result.Value.FilteredSourceValueCount.Should().Be(1);
        result.Value.SelectValuesWithNonBlankSource.Should().Be(0); // correctly classified as Text, not Select
        result.Value.ValueOptionIdNonNullRate.Should().Be(1.0);
    }
}
