using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// The schema export — Wave 6 row 6.5.
///
/// THREE PROPERTIES THIS FILE EXISTS FOR
/// -------------------------------------
/// 1. <b>Every identifier is a natural key.</b> A bundle carrying a Guid or an encrypted id is not
///    portable — a Guid is per-environment and an encrypted id is not even stable within one, since
///    AES-GCM uses a fresh nonce per call. Such a bundle would import as a pile of unrelated new rows.
/// 2. <b>Both tables are read.</b> ValidatorKind/ValidatorParam live only on CustomField;
///    FieldGroupId lives only on the FieldDefinition twin. Reading one would silently drop half the
///    schema, and the loss would surface on re-import.
/// 3. <b>Restricted fields are omitted.</b> A machine-readable bundle whose whole purpose is to be
///    moved elsewhere is a more attractive read-around than a spreadsheet, not a less attractive one.
/// </summary>
public sealed class ExportSchemaQueryHandlerTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid GroupId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _definitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldGroupRepository _groups = Substitute.For<IFieldGroupRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICustomFieldRestrictionResolver _restrictions =
        Substitute.For<ICustomFieldRestrictionResolver>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly ExportSchemaQueryHandler _sut;

    public ExportSchemaQueryHandlerTests()
    {
        _entityTypes.IsRegistered(Arg.Any<string>()).Returns(true);
        _entityTypes.Get(Arg.Any<string>()).Returns(call => new EntityTypeItem(
            call.Arg<string>(), "M", "D", "D", permissionResource: call.Arg<string>() + "-resource"));
        _restrictions.GetRestrictedKeys(Arg.Any<string>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        _definitions.GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _groups.GetByEntityTypeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.Arg<string>());

        _sut = new ExportSchemaQueryHandler(
            _fields, _definitions, _groups, _entityTypes, _restrictions, _l);
    }

    private static CustomField Field(
        string key = "jersey_size",
        string entityTypeKey = "staff",
        Guid? id = null,
        Guid? tenantId = null,
        int sortOrder = 0) => new()
        {
            Id = id ?? Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = entityTypeKey,
            Key = key,
            LabelEn = "Jersey size",
            LabelAr = "مقاس القميص",
            ValueType = CustomFieldValueType.Select,
            Options = "Small\nLarge",
            OptionsAr = "صغير\nكبير",
            ValidatorKind = CustomFields.Domain.Enums.ValidatorKind.PostalCode,
            ValidatorParam = "EG",
            Sensitivity = FieldSensitivity.Confidential,
            IsExportable = false,
            IsRequired = true,
            SortOrder = sortOrder,
        };

    private static FieldGroup Group(
        string stableKey = "contact", string entityTypeKey = "staff", Guid? id = null,
        Guid? tenantId = null) => new()
        {
            Id = id ?? GroupId,
            TenantId = tenantId,
            EntityTypeKey = entityTypeKey,
            StableKey = stableKey,
            LabelEn = "Contact",
            SortOrder = 1,
        };

    private void FieldsAre(params CustomField[] fields) =>
        _fields.GetPagedAsync(
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns((fields, fields.Length));

    // ── Natural keys only ───────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TheBundle_ShouldContainNoGuidsAnywhere()
    {
        // THE PORTABILITY TEST. Serialised and swept, rather than asserted field by field, because a
        // field-by-field check only covers the fields someone remembered.
        var id = Guid.NewGuid();
        FieldsAre(Field(id: id, tenantId: TenantId));

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);
        json.Should().NotContain(id.ToString());
        json.Should().NotContain(TenantId.ToString());
        json.Should().NotContain(GroupId.ToString());
    }

    [Fact]
    public async Task ADefinition_ShouldBeIdentifiedByEntityTypeAndKey()
    {
        FieldsAre(Field(key: "jersey_size", entityTypeKey: "staff"));

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions.Should().HaveCount(1);
        result.Value.Definitions[0].EntityTypeKey.Should().Be("staff");
        result.Value.Definitions[0].Key.Should().Be("jersey_size");
    }

    [Fact]
    public async Task AGroupReference_ShouldBeAStableKey_NotAnId()
    {
        var fieldId = Guid.NewGuid();
        FieldsAre(Field(id: fieldId));
        _definitions.GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new FieldDefinition
            {
                Id = fieldId, EntityTypeKey = "staff", StableKey = "jersey_size",
                LabelEn = "Jersey size", FieldGroupId = GroupId,
            }]);
        _groups.GetByEntityTypeAsync("staff", Arg.Any<CancellationToken>())
            .Returns([Group(stableKey: "contact")]);

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions[0].GroupStableKey.Should().Be("contact");
    }

    [Fact]
    public async Task AnUnresolvableGroup_ShouldExportAsUngrouped_NotFailTheExport()
    {
        // A twin can point at a soft-deleted group: OnDelete(SetNull) only fires on a HARD delete, and
        // the delete handler soft-deletes. Ungrouped is always a legal state, and refusing to export a
        // whole schema because one group is in the recycle bin would be a worse trade.
        var fieldId = Guid.NewGuid();
        FieldsAre(Field(id: fieldId));
        _definitions.GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new FieldDefinition
            {
                Id = fieldId, EntityTypeKey = "staff", StableKey = "jersey_size",
                LabelEn = "Jersey size", FieldGroupId = Guid.NewGuid(),
            }]);

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.IsFailure.Should().BeFalse();
        result.Value.Definitions[0].GroupStableKey.Should().BeNull();
    }

    // ── Both tables ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TheValidator_ShouldComeFromTheCustomFieldTable()
    {
        // ValidatorKind/ValidatorParam exist ONLY on CustomField. An export that read the twin alone
        // would drop them silently.
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions[0].ValidatorKind.Should()
            .Be(CustomFields.Domain.Enums.ValidatorKind.PostalCode);
        result.Value.Definitions[0].ValidatorParam.Should().Be("EG");
    }

    [Fact]
    public async Task TheClassification_ShouldBeCarried()
    {
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions[0].Sensitivity.Should().Be(FieldSensitivity.Confidential);
        result.Value.Definitions[0].IsExportable.Should().BeFalse();
    }

    [Fact]
    public async Task BothOptionListsShouldBeCarriedVerbatim()
    {
        // Positionally aligned, so a lost or reordered list misaligns every Arabic label after it.
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions[0].Options.Should().Be("Small\nLarge");
        result.Value.Definitions[0].OptionsAr.Should().Be("صغير\nكبير");
    }

    // ── Field-level security ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ARestrictedField_ShouldBeOmitted()
    {
        FieldsAre(Field(key: "salary"), Field(key: "jersey_size"));
        _restrictions.GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions.Select(d => d.Key).Should().BeEquivalentTo(["jersey_size"]);
    }

    [Fact]
    public async Task AnUnregisteredEntityType_ShouldHaveItsDefinitionsOmitted()
    {
        // Deny-by-default: with no permission resource there is no way to know whether its fields are
        // restricted.
        FieldsAre(Field(key: "orphan", entityTypeKey: "ghost"), Field(key: "jersey_size"));
        _entityTypes.Get("ghost").Returns((EntityTypeItem?)null);

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions.Select(d => d.Key).Should().BeEquivalentTo(["jersey_size"]);
    }

    // ── Groups ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AnEmptyGroup_ShouldStillBeExported()
    {
        // An admin arranged the form that way. Dropping unreferenced groups would make a round trip
        // lossy -- export, re-import, and the empty group is gone.
        FieldsAre(Field());
        _groups.GetByEntityTypeAsync("staff", Arg.Any<CancellationToken>())
            .Returns([Group(stableKey: "unused")]);

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Groups.Select(g => g.StableKey).Should().Contain("unused");
    }

    [Fact]
    public async Task PlatformOwnership_ShouldBeRecorded()
    {
        // So an import into a tenant context can REFUSE rather than silently converting a platform
        // group into a tenant-owned one.
        FieldsAre(Field(tenantId: null));
        _groups.GetByEntityTypeAsync("staff", Arg.Any<CancellationToken>())
            .Returns([Group(tenantId: null)]);

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions[0].IsGlobal.Should().BeTrue();
        result.Value.Groups[0].IsGlobal.Should().BeTrue();
    }

    // ── Shape and determinism ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TheBundle_ShouldDeclareItsFormatVersion()
    {
        // An importer that does not recognise the version must refuse rather than guess: a bundle
        // half-understood is worse than one rejected, because the half it understood is already
        // written.
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.FormatVersion.Should().Be(SchemaBundle.CurrentFormatVersion);
    }

    [Fact]
    public async Task AScopedExport_ShouldRecordWhichEntityTypeItCovers()
    {
        // So an importer can tell a partial bundle from a complete one, and not read absent entity
        // types as deletions.
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery("staff"), default);

        result.Value.EntityTypeKey.Should().Be("staff");
    }

    [Fact]
    public async Task AnUnscopedExport_ShouldRecordNull()
    {
        FieldsAre(Field());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.EntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task TwoExportsOfTheSameSchema_ShouldBeByteIdentical()
    {
        // The bundle carries no timestamps and no ids precisely so this holds -- it is what makes the
        // file diffable, which is most of the point of a schema export.
        FieldsAre(Field(key: "b", sortOrder: 2), Field(key: "a", sortOrder: 1));

        var first = await _sut.Handle(new ExportSchemaQuery(), default);
        var second = await _sut.Handle(new ExportSchemaQuery(), default);

        System.Text.Json.JsonSerializer.Serialize(first.Value)
            .Should().Be(System.Text.Json.JsonSerializer.Serialize(second.Value));
    }

    [Fact]
    public async Task DefinitionOrder_ShouldBeDeterministic_NotRepositoryOrder()
    {
        FieldsAre(
            Field(key: "zebra", entityTypeKey: "staff", sortOrder: 2),
            Field(key: "alpha", entityTypeKey: "player", sortOrder: 1),
            Field(key: "apple", entityTypeKey: "staff", sortOrder: 1));

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.Value.Definitions.Select(d => $"{d.EntityTypeKey}/{d.Key}")
            .Should().ContainInOrder("player/alpha", "staff/apple", "staff/zebra");
    }

    // ── Guards ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AnUnknownEntityTypeKey_ShouldFail_NotReturnAnEmptyBundle()
    {
        _entityTypes.IsRegistered("typo").Returns(false);

        var result = await _sut.Handle(new ExportSchemaQuery("typo"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task AnOverSizedExport_ShouldBeRefused()
    {
        FieldsAre(Enumerable.Range(0, 10_001).Select(i => Field(key: $"f{i}")).ToArray());

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task AnEmptySchema_ShouldExportAsAValidEmptyBundle()
    {
        FieldsAre();

        var result = await _sut.Handle(new ExportSchemaQuery(), default);

        result.IsFailure.Should().BeFalse();
        result.Value.Definitions.Should().BeEmpty();
        result.Value.Groups.Should().BeEmpty();
        result.Value.FormatVersion.Should().Be(SchemaBundle.CurrentFormatVersion);
    }
}
