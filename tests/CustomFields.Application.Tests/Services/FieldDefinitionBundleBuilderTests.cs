using Core.Application.Localization;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.Logging.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using FluentAssertions;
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
        });

    private readonly FieldDefinitionBundleBuilder _builder = new(Registry);

    private static CustomField Field(
        CustomFieldValueType type, string? options = null, Guid? id = null, Guid? tenantId = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "party.person",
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
        bundle.Version.PublishedAtUtc.Should().Be(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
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
        var bundle = _builder.Build(Field(CustomFieldValueType.Select, options: "Small\nMedium\nMedium\nLarge"));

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
        var bundle = _builder.Build(Field(CustomFieldValueType.Select, options: "A\nB", tenantId: tenantId));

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
            EntityTypeKey = "party.person",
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
            EntityTypeKey = "party.person",
            Key = "priority",
            LabelEn = "Priority",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        var bundle = _builder.Build(source);

        bundle.Definition.IsActive.Should().BeTrue();
    }
}
