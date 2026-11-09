using AwesomeAssertions;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CustomFields.Application.Tests.Domain;

/// <summary>
/// Asserts against the real EF model that <c>CustomFieldsDbContext</c> builds, so these hold for
/// whatever the configurations actually say rather than for what a migration happened to emit once.
///
/// <para>
/// The delete behaviours are the point. <c>FieldVersion</c> and <c>FieldOption</c> each already carry
/// a cascading FK, so a second cascading path converging on either table produces SQL Server error
/// 1785 -- a defect this module has shipped twice and documents at length in
/// <c>EntityFieldValueOptionConfiguration</c>. Cascade is also the friendlier-looking choice, so a
/// future reader "tidying up" an FK with no <c>OnDelete</c> call is the realistic failure. It would
/// break only on SqlServer, only at migration time, and only for whoever runs it next.
/// </para>
/// </summary>
public class OptionSetModelConfigurationTests
{
    private static IModel Model()
    {
        // CustomFieldsDbContext is abstract (one concrete subclass per provider), so the model comes
        // from the same factory every other test in this assembly uses rather than from a hand-built
        // context. That also means these assertions run against the configurations as actually
        // composed, not against a partial model assembled here.
        using var ctx = TestSupport.CustomFieldsTestDbContextFactory.Create(Guid.NewGuid());
        return ctx.Model;
    }

    private static IForeignKey Fk(IModel model, Type declaring, string fkProperty)
    {
        var entity = model.FindEntityType(declaring)!;
        return entity.GetForeignKeys().Single(f => f.Properties.Any(p => p.Name == fkProperty));
    }

    [Theory]
    [InlineData(typeof(FieldVersion), nameof(FieldVersion.OptionSetVersionId))]
    [InlineData(typeof(FieldOption), nameof(FieldOption.OptionSetItemId))]
    public void The_new_foreign_keys_do_not_cascade(Type declaring, string fkProperty)
    {
        var fk = Fk(Model(), declaring, fkProperty);

        fk.DeleteBehavior.Should().NotBe(DeleteBehavior.Cascade);
        fk.DeleteBehavior.Should().NotBe(DeleteBehavior.ClientCascade);
    }

    [Theory]
    [InlineData(typeof(FieldVersion), nameof(FieldVersion.OptionSetVersionId))]
    [InlineData(typeof(FieldOption), nameof(FieldOption.OptionSetItemId))]
    public void The_new_foreign_keys_are_optional(Type declaring, string fkProperty)
    {
        // Every row that exists today has no set binding and no provenance. A required FK would make
        // the migration unapplyable.
        Fk(Model(), declaring, fkProperty).IsRequired.Should().BeFalse();
    }

    [Fact]
    public void One_set_item_materialises_at_most_once_per_field_version()
    {
        var entity = Model().FindEntityType(typeof(FieldOption))!;

        var index = entity
            .GetIndexes()
            .Single(i =>
                i.Properties.Select(p => p.Name)
                    .SequenceEqual([
                        nameof(FieldOption.FieldVersionId),
                        nameof(FieldOption.OptionSetItemId),
                    ])
            );

        index.IsUnique.Should().BeTrue();
    }

    [Fact]
    public void The_existing_option_key_uniqueness_is_untouched()
    {
        // Materialisation must not have loosened the invariant that EntityFieldValue.ValueOptionId
        // depends on.
        var entity = Model().FindEntityType(typeof(FieldOption))!;

        entity
            .GetIndexes()
            .Single(i =>
                i.Properties.Select(p => p.Name)
                    .SequenceEqual([nameof(FieldOption.FieldVersionId), nameof(FieldOption.Key)])
            )
            .IsUnique.Should()
            .BeTrue();
    }

    [Theory]
    [InlineData(typeof(OptionSetVersion), nameof(OptionSetVersion.OptionSetId))]
    [InlineData(typeof(OptionSetItem), nameof(OptionSetItem.OptionSetVersionId))]
    public void The_option_set_aggregate_cascades_internally(Type declaring, string fkProperty)
    {
        // Inside the new aggregate there is exactly one path into each table, so cascade is both safe
        // and correct: deleting a set should take its versions and their items with it.
        var fk = Fk(Model(), declaring, fkProperty);

        fk.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        fk.IsRequired.Should().BeTrue();
    }

    [Fact]
    public void A_platform_owned_set_has_no_database_uniqueness_protection_and_that_is_recorded_here()
    {
        // The index exists and is unique, which is all EF can express. On SqlServer and Oracle it is
        // auto-filtered to "TenantId IS NOT NULL"; on PostgreSql NULLs compare distinct. Either way
        // two platform-global sets can share a StableKey, so the create handler's application-level
        // guard is the real enforcement. Asserted so that nobody later reads this index as complete
        // protection -- the same trap row 6.5 fell into.
        var entity = Model().FindEntityType(typeof(OptionSet))!;

        entity
            .GetIndexes()
            .Single(i =>
                i.Properties.Select(p => p.Name)
                    .SequenceEqual([nameof(OptionSet.TenantId), nameof(OptionSet.StableKey)])
            )
            .IsUnique.Should()
            .BeTrue();

        // The leading column being nullable is precisely why the protection is partial.
        entity.FindProperty(nameof(OptionSet.TenantId))!.IsNullable.Should().BeTrue();
    }

    [Fact]
    public void Materialised_labels_cannot_be_truncated_on_the_way_into_a_field_option()
    {
        // OptionSetItem values are copied straight into FieldOption. A wider column here than there
        // would fail materialisation at runtime for a long label; a narrower one would silently
        // truncate. They must match exactly.
        var model = Model();
        var item = model.FindEntityType(typeof(OptionSetItem))!;
        var option = model.FindEntityType(typeof(FieldOption))!;

        foreach (var name in new[] { "Key", "LabelEn", "LabelAr", "Color", "IconKey" })
        {
            item.FindProperty(name)!
                .GetMaxLength()
                .Should()
                .Be(option.FindProperty(name)!.GetMaxLength(), name);
        }
    }
}
