using System.Reflection;
using API.Controllers;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Import half of Wave 6 row 6.5, counterpart to <c>ExportSchemaQueryHandlerTests</c>.
///
/// THE ONE POLICY THIS FILE MUST PIN BEYOND ANY REINTERPRETATION
/// ----------------------------------------------------------------
/// A field group whose <c>StableKey</c> already exists is REFUSED outright -- nothing created,
/// nothing updated, reported back as Skipped -- and that refusal never blocks any OTHER group in
/// the same call from being Created. See the "collision" section below.
/// </summary>
public sealed class ImportSchemaBundleCommandHandlerTests
{
    private readonly IFieldGroupRepository _groups = Substitute.For<IFieldGroupRepository>();
    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions = Substitute.For<IFieldOptionRepository>();
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder = Substitute.For<IFieldDefinitionBundleBuilder>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    // Real registry + real handlers + real bundle builder, same convention
    // CreateCustomFieldCommandHandlerTests uses -- this handler's options-ownership and
    // reference-target gates, and the twin shape FieldDefinitionBundleBuilder produces, are all
    // real behaviour, not something worth re-mocking by hand.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly ImportSchemaBundleCommandHandler _handler;

    public ImportSchemaBundleCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.Arg<string>());

        _registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(_l),
            new BooleanValueTypeHandler(_l),
            new DateValueTypeHandler(_l),
            new SelectValueTypeHandler(_l),
        });

        var realBundleBuilder = new FieldDefinitionBundleBuilder(_registry);
        _bundleBuilder.Build(Arg.Any<Entity>()).Returns(ci => realBundleBuilder.Build(ci.Arg<Entity>()));

        _entityTypes.IsRegistered(Arg.Any<string>()).Returns(true);
        _fields.KeyExistsAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new ImportSchemaBundleCommandHandler(
            _groups, _fields, _fieldDefinitions, _fieldVersions, _fieldOptions,
            _bundleBuilder, _registry, _entityTypes, _currentUser, _unitOfWork, _l);
    }

    private static SchemaGroup Group(
        string stableKey = "contact", string entityTypeKey = "staff", bool isGlobal = false) =>
        new(entityTypeKey, stableKey, "Contact", "التواصل", 0, isGlobal);

    private static SchemaDefinition Definition(
        string key = "jersey_size",
        string entityTypeKey = "staff",
        string? groupStableKey = "contact",
        CustomFieldValueType valueType = CustomFieldValueType.Text,
        bool isGlobal = false) =>
        new(entityTypeKey, key, "Jersey size", null, null, null, valueType, false, true, 0,
            null, null, null, null, FieldSensitivity.None, true, groupStableKey, isGlobal);

    private static SchemaBundle Bundle(
        IReadOnlyList<SchemaGroup>? groups = null, IReadOnlyList<SchemaDefinition>? definitions = null) =>
        new(SchemaBundle.CurrentFormatVersion, null, groups ?? [], definitions ?? []);

    // ── New groups create cleanly ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldCreateTheGroupAndItsFields_WhenStableKeyIsEntirelyNew()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(groups: [Group()], definitions: [Definition()]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups.Should().ContainSingle();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Created);
        result.Value.Groups[0].FieldsCreated.Should().Be(1);
        result.Value.CreatedCount.Should().Be(1);
        await _groups.Received(1).AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        await _fields.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _fieldDefinitions.Received(1).AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateAnEmptyGroup_WhenTheBundleDescribesNoFieldsForIt()
    {
        // Mirrors the export side's own "an empty group is still exported" guarantee -- a group
        // with no member fields in the bundle is not an error, it's a legitimate empty grouping.
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);

        var bundle = Bundle(groups: [Group()], definitions: []);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Created);
        result.Value.Groups[0].FieldsCreated.Should().Be(0);
        await _groups.Received(1).AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        await _fields.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    // ── The decided collision policy ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldSkipAndCreateNothing_WhenStableKeyCollidesWithAnExistingGroup()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(true);

        var bundle = Bundle(groups: [Group()], definitions: [Definition()]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Skipped);
        result.Value.Groups[0].Reason.Should().NotBeNullOrEmpty();
        result.Value.Groups[0].FieldsCreated.Should().Be(0);
        result.Value.SkippedCount.Should().Be(1);

        // Nothing created AND nothing mutated -- the existing group is byte-for-byte unchanged
        // because no code path here ever reads it, let alone writes to it.
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        _groups.DidNotReceive().Update(Arg.Any<FieldGroup>());
        await _fields.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _fieldDefinitions.DidNotReceive().AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateTheNewGroup_AndSkipTheCollidingGroup_InTheSameCall()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(true);
        _groups.StableKeyExistsAsync("staff", "compliance", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(
            groups: [Group(stableKey: "contact"), Group(stableKey: "compliance")],
            definitions:
            [
                Definition(key: "jersey_size", groupStableKey: "contact"),
                Definition(key: "badge_number", groupStableKey: "compliance"),
            ]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups.Should().HaveCount(2);
        result.Value.Groups[0].StableKey.Should().Be("contact");
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Skipped);
        result.Value.Groups[1].StableKey.Should().Be("compliance");
        result.Value.Groups[1].Outcome.Should().Be(ImportedGroupOutcome.Created);
        result.Value.Groups[1].FieldsCreated.Should().Be(1);

        // Exactly ONE group and ONE field were created -- the colliding half contributed nothing.
        await _groups.Received(1).AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        await _fields.Received(1).AddAsync(
            Arg.Is<Entity>(e => e.Key == "badge_number"), Arg.Any<CancellationToken>());
        await _fields.DidNotReceive().AddAsync(
            Arg.Is<Entity>(e => e.Key == "jersey_size"), Arg.Any<CancellationToken>());
    }

    // ── Entity-type-key casing is canonicalized before any DB comparison or write ──────────────

    [Fact]
    public async Task Handle_ShouldCanonicalizeEntityTypeKeyCasing_ForCollisionChecksAndPersistence()
    {
        // The registry itself resolves case-insensitively (EntityTypeRegistry's backing
        // dictionary), but every OTHER write path into these tables persists under the registry's
        // OWN casing. A hand-edited bundle naming the group "Staff" against a registry entry
        // registered as "staff" must collision-check and persist as "staff" -- never fork a second
        // on-disk spelling of the same entity type.
        var canonical = new EntityTypeItem("staff", "Hrms", "Staff", "الموظفون", "hrms-staff");
        _entityTypes.Get("Staff").Returns(canonical);
        _entityTypes.IsRegistered("Staff").Returns(true);
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);
        _fields.KeyExistsAsync("staff", "jersey_size", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(
            groups: [Group(entityTypeKey: "Staff")],
            definitions: [Definition(entityTypeKey: "Staff")]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Created);

        // The collision and field-key checks ran against the CANONICAL casing, never the bundle's
        // "Staff" -- this is the exact comparison every other create path uses.
        await _groups.Received(1).StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>());
        await _fields.Received(1).KeyExistsAsync("staff", "jersey_size", null, Arg.Any<CancellationToken>());

        // And what actually lands on disk is canonical too, not a second "Staff"-cased fork.
        await _groups.Received(1).AddAsync(
            Arg.Is<FieldGroup>(g => g.EntityTypeKey == "staff"), Arg.Any<CancellationToken>());
        await _fields.Received(1).AddAsync(
            Arg.Is<Entity>(e => e.EntityTypeKey == "staff"), Arg.Any<CancellationToken>());
    }

    // ── Per-group business failures never block the rest of the call ──────────────────────────

    [Fact]
    public async Task Handle_ShouldFailOnlyThatGroup_WhenItsEntityTypeIsUnregistered_AndStillCreateOthers()
    {
        _entityTypes.IsRegistered("ghost").Returns(false);
        _groups.StableKeyExistsAsync(
                Arg.Any<string>(), Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(
            groups:
            [
                Group(entityTypeKey: "ghost", stableKey: "orphan"),
                Group(entityTypeKey: "staff", stableKey: "compliance"),
            ],
            definitions:
            [
                Definition(entityTypeKey: "staff", key: "badge_number", groupStableKey: "compliance"),
            ]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Failed);
        result.Value.Groups[0].Reason.Should().NotBeNullOrEmpty();
        result.Value.Groups[1].Outcome.Should().Be(ImportedGroupOutcome.Created);
        await _groups.Received(1).AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailTheGroup_WhenItRequestsGlobal_AndTheCallerIsNotSuperAdmin()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.IsSuperAdmin.Returns(false);

        var bundle = Bundle(groups: [Group(isGlobal: true)], definitions: []);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Failed);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailTheGroup_WhenAFieldKeyAlreadyExists()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);
        _fields.KeyExistsAsync("staff", "jersey_size", null, Arg.Any<CancellationToken>()).Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(groups: [Group()], definitions: [Definition()]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Failed);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        await _fields.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailTheGroup_WhenASelectFieldCarriesNoOptions()
    {
        _groups.StableKeyExistsAsync("staff", "contact", null, Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var bundle = Bundle(
            groups: [Group()],
            definitions: [Definition(valueType: CustomFieldValueType.Select)]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Groups[0].Outcome.Should().Be(ImportedGroupOutcome.Failed);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    // ── Malformed bundles fail validation cleanly, never a 500 ─────────────────────────────────

    [Fact]
    public async Task Handle_ShouldFailValidation_WhenAGroupIsMissingARequiredLabel()
    {
        var bundle = Bundle(groups: [Group() with { LabelEn = "" }], definitions: []);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        // The shape gate runs BEFORE any database access at all.
        await _groups.DidNotReceiveWithAnyArgs().StableKeyExistsAsync(
            default!, default!, default, default);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailValidation_WhenTheStableKeyGrammarIsInvalid()
    {
        var bundle = Bundle(groups: [Group() with { StableKey = "Not Valid!" }], definitions: []);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailValidation_WhenADefinitionHasAnOutOfRangeValueType()
    {
        // Same JsonStringEnumConverter integer-cast gap CreateCustomFieldCommandHandler's own D1
        // finding documents: {"valueType": 999} deserializes cleanly onto this enum.
        var bundle = Bundle(
            groups: [Group()],
            definitions: [Definition() with { ValueType = (CustomFieldValueType)999 }]);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailValidation_WhenTwoGroupsInTheBundleShareTheSameNaturalKey()
    {
        var bundle = Bundle(groups: [Group(), Group()], definitions: []);

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _groups.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailValidation_WhenTheFormatVersionIsUnrecognized()
    {
        var bundle = Bundle() with { FormatVersion = 999 };

        var result = await _handler.Handle(new ImportSchemaBundleCommand(bundle), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    // ── The permission gate ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void ImportSchema_ShouldRequireBothFieldGroupAndCustomFieldCreatePermissions()
    {
        // Declarative, same as every other endpoint in this module -- there is no in-handler
        // permission re-check to unit test (only the IsGlobal Super-Admin re-checks are handler-
        // level). Removing or renaming either attribute below turns this red.
        var method = typeof(CustomFieldsController).GetMethod(nameof(CustomFieldsController.ImportSchema));

        method.Should().NotBeNull();

        var permissions = method!
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .Select(a => a.Permission)
            .ToList();

        permissions.Should().BeEquivalentTo(["custom-field-groups.create", "custom-fields.create"]);
    }
}
