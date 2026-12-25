using AstraFlow.Assertions;
using Core.Application.Localization;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Services;

public sealed class FieldDefinitionBundleBuilderTests
{
    // Wave 2 Step 2.1 Task 9: FieldDefinitionBundleBuilder now depends on
    // IValueTypeHandlerRegistry for its own registry-driven Options-ownership
    // check -- a real registry + real handlers (not mocked), same convention
    // GetEntityCustomFieldValuesQueryHandlerTests/SaveEntityCustomFieldValuesCommandHandlerTests
    // already use, since mocking OwnsOptions would just re-assert "the builder
    // calls what I told it to call."
    private static readonly ILocalizer Localizer = Substitute.For<ILocalizer>();

    private static readonly IValueTypeHandlerRegistry Registry = new ValueTypeHandlerRegistry(
        new IValueTypeHandler[]
        {
            new TextValueTypeHandler(Localizer, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(Localizer),
            new BooleanValueTypeHandler(Localizer),
            new DateValueTypeHandler(Localizer),
            new SelectValueTypeHandler(Localizer),
        }
    );

    private readonly FieldDefinitionBundleBuilder _builder = new(Registry);

    private static CustomField Field(
        CustomFieldValueType type,
        string? options = null,
        Guid? id = null,
        Guid? tenantId = null,
        string? optionsAr = null
    ) =>
        new()
        {
            OptionsAr = optionsAr,
            Id = id ?? Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
            LabelAr = "مقاس القميص",
            ValueType = type,
            IsRequired = false,
            Options = options,
            SortOrder = 0,
            IsActive = true,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

    [Fact]
    public void Build_ShouldReuseSourceId_ForDefinition()
    {
        var sourceId = Guid.NewGuid();
        var bundle = _builder.Build(Field(CustomFieldValueType.Text, id: sourceId));

        bundle.Definition.Id.Should().Be(sourceId);
        bundle.Version.FieldDefinitionId.Should().Be(sourceId);
    }

    [Fact]
    public void Build_ShouldSetPublishedStatusAndBackdatedTimestamp()
    {
        var bundle = _builder.Build(Field(CustomFieldValueType.Number));

        bundle.Definition.Status.Should().Be(FieldDefinitionStatus.Published);
        bundle.Definition.CurrentVersionNumber.Should().Be(1);
        bundle.Version.Status.Should().Be(FieldVersionStatus.Published);
        bundle
            .Version.PublishedAtUtc.Should()
            .Be(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        bundle.Version.PublishedBy.Should().BeNull();
    }

    [Fact]
    public void Build_ShouldProduceNoOptions_ForNonSelectField()
    {
        var bundle = _builder.Build(Field(CustomFieldValueType.Text));

        bundle.Options.Should().BeEmpty();
    }

    [Fact]
    public void Build_ShouldProducePositionalOptions_PreservingDuplicatesAndOrder_ForSelectField()
    {
        var bundle = _builder.Build(
            Field(CustomFieldValueType.Select, options: "Small\nMedium\nMedium\nLarge")
        );

        bundle.Options.Should().HaveCount(4);
        bundle.Options.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3", "opt-4");
        bundle.Options.Select(o => o.LabelEn).Should().Equal("Small", "Medium", "Medium", "Large");
        bundle.Options.Should().OnlyContain(o => o.FieldVersionId == bundle.Version.Id);
        bundle.Options.Should().OnlyContain(o => o.Status == FieldOptionStatus.Active);
    }

    [Fact]
    public void Build_ShouldStampTenantId_OnEveryEntity()
    {
        var tenantId = Guid.NewGuid();
        var bundle = _builder.Build(
            Field(CustomFieldValueType.Select, options: "A\nB", tenantId: tenantId)
        );

        bundle.Definition.TenantId.Should().Be(tenantId);
        bundle.Version.TenantId.Should().Be(tenantId);
        bundle.Options.Should().OnlyContain(o => o.TenantId == tenantId);
    }

    [Fact]
    public void Build_ShouldCopySourceIsActive_WhenSourceIsDeactivated()
    {
        var source = new CustomField
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
            Key = "priority",
            LabelEn = "Priority",
            ValueType = CustomFieldValueType.Text,
            IsActive = false,
            CreatedAt = DateTime.UtcNow,
        };

        var bundle = _builder.Build(source);

        bundle.Definition.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Build_ShouldDefaultIsActiveTrue_WhenSourceIsActive()
    {
        var source = new CustomField
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
            Key = "priority",
            LabelEn = "Priority",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        var bundle = _builder.Build(source);

        bundle.Definition.IsActive.Should().BeTrue();
    }

    // ── Bilingual options ───────────────────────────────────────────────────────────────────────
    //
    // FieldOption.LabelAr existed since Wave 1 with NOTHING ever writing to it -- the builder
    // hardcoded null. These pin the column that finally populates it.

    [Fact]
    public void Build_ShouldPopulateArabicLabelsPositionally()
    {
        var field = Field(
            CustomFieldValueType.Select,
            options: "Small\nMedium\nLarge",
            optionsAr: "صغير\nمتوسط\nكبير"
        );

        var bundle = _builder.Build(field);

        bundle.Options.Should().HaveCount(3);
        bundle.Options[0].LabelEn.Should().Be("Small");
        bundle.Options[0].LabelAr.Should().Be("صغير");
        bundle.Options[2].LabelEn.Should().Be("Large");
        bundle.Options[2].LabelAr.Should().Be("كبير");
    }

    [Fact]
    public void Build_ShouldLeaveArabicNull_ForOptionsBeyondTheTranslatedList()
    {
        // A partially translated field is legal and must not throw or misalign: entries past the end
        // of the Arabic list simply have none, and fall back to English at render time.
        var field = Field(
            CustomFieldValueType.Select,
            options: "Small\nMedium\nLarge",
            optionsAr: "صغير"
        );

        var bundle = _builder.Build(field);

        bundle.Options[0].LabelAr.Should().Be("صغير");
        bundle.Options[1].LabelAr.Should().BeNull();
        bundle.Options[2].LabelAr.Should().BeNull();
    }

    [Fact]
    public void Build_ShouldLeaveEveryArabicLabelNull_WhenNoTranslationsExist()
    {
        // The pre-existing shape: every field created before this column existed. Nothing changes for
        // it, which is the whole point of a nullable parallel column rather than reshaping Options.
        var bundle = _builder.Build(Field(CustomFieldValueType.Select, options: "Small\nMedium"));

        bundle.Options.Should().OnlyContain(o => o.LabelAr == null);
        bundle.Options.Should().HaveCount(2);
    }

    [Fact]
    public void Build_ShouldIgnoreArabicOptions_ForATypeThatOwnsNoOptions()
    {
        // Guarded by the same ownership check as Options itself, so a Text field carrying stray
        // Arabic labels produces no options at all rather than orphan rows that would resurface if
        // the type were later flipped to Select.
        var bundle = _builder.Build(
            Field(CustomFieldValueType.Text, options: "a\nb", optionsAr: "أ\nب")
        );

        bundle.Options.Should().BeEmpty();
    }

    [Fact]
    public void Build_ShouldTrimArabicLabels_TheSameWayEnglishOnesAre()
    {
        // Both lists go through the same parser, which trims -- so a stored list with incidental
        // whitespace cannot make the two lists disagree about how many entries there are.
        var field = Field(
            CustomFieldValueType.Select,
            options: "Small \n Medium",
            optionsAr: " صغير \n متوسط "
        );

        var bundle = _builder.Build(field);

        bundle.Options[0].LabelAr.Should().Be("صغير");
        bundle.Options[1].LabelAr.Should().Be("متوسط");
    }

    // -- Wave 6 ruling R10: classification copied from the source, not hardcoded ----------------
    //
    // These two columns were pinned to false/None here with nothing able to set them, which meant
    // an exporter honouring IsExportable would have found ZERO exportable columns. That is the
    // whole defect R10 identified, so the copy is pinned rather than assumed.

    [Fact]
    public void Build_ShouldCopyIsExportableFromTheSource()
    {
        var field = Field(CustomFieldValueType.Text);
        field.IsExportable = false;

        _builder.Build(field).Definition.IsExportable.Should().BeFalse();
    }

    [Fact]
    public void Build_ShouldCopyIsExportableTrueFromTheSource()
    {
        // The default, and the one that matters: hardcoding false here is what made the exporter
        // emit nothing, and a test asserting only the false case would pass with it hardcoded.
        var field = Field(CustomFieldValueType.Text);
        field.IsExportable = true;

        _builder.Build(field).Definition.IsExportable.Should().BeTrue();
    }

    [Theory]
    [InlineData(FieldSensitivity.None)]
    [InlineData(FieldSensitivity.Internal)]
    [InlineData(FieldSensitivity.Confidential)]
    [InlineData(FieldSensitivity.Restricted)]
    public void Build_ShouldCopyEverySensitivityLevelFromTheSource(FieldSensitivity level)
    {
        // Every level, not just one: a mutation pinning this to a single constant passes a
        // single-value test.
        var field = Field(CustomFieldValueType.Text);
        field.Sensitivity = level;

        _builder.Build(field).Definition.Sensitivity.Should().Be(level);
    }

    [Fact]
    public void Build_ShouldStillHardcodeIsSearchableFalse()
    {
        // Deliberately NOT wired to a source column. Nothing reads IsSearchable -- its only consumer
        // would be row 6.1's projection, which is blocked on the cross-module query contract. Adding
        // a write path for a flag no code reads would create exactly the inert column R10 catalogued
        // four of, so this pins the decision rather than leaving it to look like an oversight.
        _builder
            .Build(Field(CustomFieldValueType.Text))
            .Definition.IsSearchable.Should()
            .BeFalse();
    }
}
