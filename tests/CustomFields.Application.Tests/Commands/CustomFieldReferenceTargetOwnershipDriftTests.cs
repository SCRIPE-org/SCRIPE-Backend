using System;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Wave 4 follow-up: pins the ONE shared <c>ReferenceTargetOwnership</c> gate that both
/// <see cref="CreateCustomFieldCommandHandler"/> and <see cref="UpdateCustomFieldCommandHandler"/> must
/// run before persisting <c>CustomField.ReferenceTargetEntityTypeKey</c> — sibling to
/// <see cref="CustomFieldOptionsOwnershipDriftTests"/> and
/// <see cref="CustomFieldValidatorOwnershipDriftTests"/>, and written because this module has twice
/// shipped a bug caused by those two handlers keeping hand-copies of one rule that later diverged.
///
/// <para>
/// <c>ReferenceTargetPinTests</c> already proves the gate itself decides correctly. What it cannot
/// prove is that either handler CALLS it, or that the value each handler persists is the gate's
/// canonical output rather than the raw request string. Both are one-line mistakes that leave every
/// other test in this solution green:
/// </para>
///
/// <list type="number">
///   <item><see cref="Both_PersistTheCanonicalRegistryKey_NotTheSubmittedCasing"/> fails if a handler
///         checks the gate and then assigns <c>request.ReferenceTargetEntityTypeKey</c> anyway — the
///         exact shape in which a normalizing gate silently stops normalizing.</item>
///   <item><see cref="Update_ReadsValueTypeFromTheEntity_NotTheRequest"/> is the load-bearing one, for
///         the same reason its validator-gate namesake is: <see cref="UpdateCustomFieldCommand"/>
///         carries no ValueType at all, so an Update that gated on anything client-supplied would let a
///         target pin be attached to a Text field — configuration the value path would then never read
///         or enforce.</item>
/// </list>
/// </summary>
public sealed class CustomFieldReferenceTargetOwnershipDriftTests
{
    private const string OwnerEntityTypeKey = "contacts.person";
    private const string FieldKey = "line_manager";
    private const string StaffKey = "hrms.staff-member";
    private const string ThemeKey = "identity.theme";
    private const string UserKey = "identity.customer-account";

    /// <summary>
    /// The real registry, because the gate resolves the pin through it and the canonical-casing
    /// assertions below are statements about that resolution. A substitute would make them statements
    /// about a mock.
    /// </summary>
    private static IEntityTypeRegistry BuildEntityTypes()
    {
        var registry = new Core.Application.Services.EntityTypeRegistry();
        registry.Register(
            OwnerEntityTypeKey,
            "Contacts",
            "Party Person",
            "الشخص",
            "person-profiles"
        );
        registry.Register(StaffKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        registry.Register(
            UserKey,
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );
        registry.Register(ThemeKey, "Identity", "Theme", "السمة", "themes");
        return registry;
    }

    private static IValueTypeHandlerRegistry BuildValueTypes(
        ILocalizer l,
        IEntityTypeRegistry entityTypes
    )
    {
        var ids = Substitute.For<IIdEncryptionService>();
        var authorizer = Substitute.For<IEntityReadAuthorizer>();
        return new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(l, NullLogger<TextValueTypeHandler>.Instance),
                new EntityReferenceValueTypeHandler(l, entityTypes, ids, authorizer),
                new UserReferenceValueTypeHandler(l, entityTypes, ids, authorizer),
            }
        );
    }

    private static ILocalizer BuildLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l["customFields.referenceTargetNotAllowed", Arg.Any<object>()]
            .Returns("A target record type is only configurable on a reference field.");
        l["customFields.referenceTargetUnknownEntityType", Arg.Any<object>()]
            .Returns("Not a registered entity type.");
        l["customFields.referenceTargetTypeNotAllowed", Arg.Any<object>()]
            .Returns("This field type cannot target that entity type.");
        return l;
    }

    /// <summary>
    /// An ICurrentUser holding exactly the definition permissions the handlers re-check. A substituted
    /// ICurrentUser denies by default, so without this every test here would pass by failing early on
    /// permissions rather than on the gate it exists to pin.
    ///
    /// <para>
    /// TenantId is deliberately left null (platform context), same as the sibling drift-test files'
    /// helper. A tenant-scoped caller makes Update's own tenant check compare the loaded entity's
    /// TenantId against it and return NotFound long before the gate this file pins ever runs, and
    /// Create's quota lookup engage for no reason.
    /// </para>
    /// </summary>
    private static ICurrentUser PermittedUser()
    {
        var user = Substitute.For<ICurrentUser>();

        // Named permissions, not Arg.Any. A blanket permit is the shape the P-7 authorization
        // harness exists to remove: it answers true to a permission the handler never asks for,
        // so a gate rewritten to check the wrong permission string would still pass here. These
        // are the two the definition write paths actually consult, matching the sibling
        // drift-test files (CustomFieldOptionsOwnershipDriftTests,
        // CustomFieldValidatorOwnershipDriftTests) exactly.
        user.HasPermission("custom-fields.update").Returns(true);
        user.HasPermission("custom-fields.delete").Returns(true);
        return user;
    }

    private static async Task<(Result<string> Result, Entity? Persisted)> RunCreateAsync(
        CustomFieldValueType valueType,
        string? submittedTarget
    )
    {
        var l = BuildLocalizer();
        var entityTypes = BuildEntityTypes();
        var valueTypes = BuildValueTypes(l, entityTypes);

        var repository = Substitute.For<ICustomFieldRepository>();
        Entity? persisted = null;
        await repository.AddAsync(Arg.Do<Entity>(e => persisted = e), Arg.Any<CancellationToken>());

        // Unlimited (-1) so the quota check never short-circuits before the gate this test pins --
        // same convention the sibling drift-test files use.
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var handler = new CreateCustomFieldCommandHandler(
            repository,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            entityTypes,
            l,
            featureChecker,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            // Real builder: the accept-path cases reach it, and an unconfigured substitute would return
            // null and throw before the handler could return a Result.
            new FieldDefinitionBundleBuilder(valueTypes),
            valueTypes,
            Substitute.For<IFieldGroupRepository>(),
            Substitute.For<IFieldRestrictionQuery>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        var command = new CreateCustomFieldCommand(
            OwnerEntityTypeKey,
            FieldKey,
            "Line Manager",
            null,
            null,
            null,
            valueType,
            false,
            null,
            0,
            ReferenceTargetEntityTypeKey: submittedTarget
        );

        return (await handler.Handle(command, CancellationToken.None), persisted);
    }

    private static async Task<(Result Result, Entity Entity)> RunUpdateAsync(
        CustomFieldValueType valueType,
        string? submittedTarget,
        string? existingTarget = null
    )
    {
        var l = BuildLocalizer();
        var entityTypes = BuildEntityTypes();
        var valueTypes = BuildValueTypes(l, entityTypes);

        var existingId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = existingId,
            EntityTypeKey = OwnerEntityTypeKey,
            Key = FieldKey,
            LabelEn = "Line Manager",
            ValueType = valueType,
            ReferenceTargetEntityTypeKey = existingTarget,
        };

        var repository = Substitute.For<ICustomFieldRepository>();
        repository.GetByIdAsync(existingId, Arg.Any<CancellationToken>()).Returns(existing);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-id").Returns(existingId);

        var handler = new UpdateCustomFieldCommandHandler(
            repository,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            ids,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            PermittedUser(),
            l,
            valueTypes,
            Substitute.For<IFieldGroupRepository>(),
            entityTypes,
            Substitute.For<IFieldRestrictionQuery>(),
            Substitute.For<IFieldVisibilityRuleLoader>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        // Deliberately: UpdateCustomFieldCommand has NO ValueType parameter. The handler must derive
        // the value type it gates against from the entity loaded above.
        var command = new UpdateCustomFieldCommand(
            "encrypted-id",
            "Line Manager",
            null,
            null,
            null,
            false,
            null,
            0,
            true,
            ReferenceTargetEntityTypeKey: submittedTarget
        );

        return (await handler.Handle(command, CancellationToken.None), existing);
    }

    // ── Both handlers share one rule ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Both_RejectATargetKeyOnANonReferenceValueType()
    {
        var create = await RunCreateAsync(CustomFieldValueType.Text, StaffKey);
        var update = await RunUpdateAsync(CustomFieldValueType.Text, StaffKey);

        create.Result.IsFailure.Should().BeTrue();
        create.Result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        update.Result.IsFailure.Should().BeTrue();
        update.Result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Both_RejectAnUnregisteredTargetEntityType()
    {
        var create = await RunCreateAsync(CustomFieldValueType.EntityReference, "nope.not-a-type");
        var update = await RunUpdateAsync(CustomFieldValueType.EntityReference, "nope.not-a-type");

        create.Result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
        update.Result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
    }

    [Fact]
    public async Task Both_RejectATargetTheValueTypesOwnAllowlistRefuses()
    {
        // identity.theme is registered and legal for EntityReference, and refused for UserReference --
        // a shared marketplace catalog row with no tenant scoping at all. This is the assertion that
        // keeps the allowlist a CODE decision: without it, pinning would be a way to widen it from data
        // an admin types in.
        var create = await RunCreateAsync(CustomFieldValueType.UserReference, ThemeKey);
        var update = await RunUpdateAsync(CustomFieldValueType.UserReference, ThemeKey);

        create.Result.IsFailure.Should().BeTrue();
        update.Result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Both_PersistTheCanonicalRegistryKey_NotTheSubmittedCasing()
    {
        // The gate returns the value to persist. A handler that runs the gate for its pass/fail answer
        // and then assigns the raw request string still passes every refusal test above -- and stores a
        // pin whose later comparison against a value's resolved key depends on the casing an admin's
        // client happened to send.
        var create = await RunCreateAsync(
            CustomFieldValueType.EntityReference,
            "  HRMS.Staff-Member  "
        );
        var update = await RunUpdateAsync(
            CustomFieldValueType.EntityReference,
            "  HRMS.Staff-Member  "
        );

        create.Result.IsSuccess.Should().BeTrue();
        create.Persisted!.ReferenceTargetEntityTypeKey.Should().Be(StaffKey);

        update.Result.IsSuccess.Should().BeTrue();
        update.Entity.ReferenceTargetEntityTypeKey.Should().Be(StaffKey);
    }

    [Fact]
    public async Task Both_AcceptAnUnpinnedReferenceField()
    {
        // Unpinned has to stay reachable: every reference field that exists today predates this column,
        // and a required pin would make each one unsavable until re-pinned.
        var create = await RunCreateAsync(CustomFieldValueType.EntityReference, null);
        var update = await RunUpdateAsync(CustomFieldValueType.EntityReference, null);

        create.Result.IsSuccess.Should().BeTrue();
        create.Persisted!.ReferenceTargetEntityTypeKey.Should().BeNull();
        update.Result.IsSuccess.Should().BeTrue();
        update.Entity.ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    // ── Update-specific ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_ReadsValueTypeFromTheEntity_NotTheRequest()
    {
        // The command carries no ValueType, so the only way this can pass is by reading the persisted
        // entity's. A handler that assumed "this is the reference-target gate, so treat every update as
        // a reference field" would accept the pin here and store configuration on a Text field that
        // nothing on the value path would ever enforce.
        var update = await RunUpdateAsync(CustomFieldValueType.Text, StaffKey);

        update.Result.IsFailure.Should().BeTrue();
        update.Entity.ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task Update_UnpinsAField_WhenTheRequestOmitsThePin()
    {
        // Full-replace, like every other property this command carries. Deliberate rather than
        // incidental -- and it is exactly why CustomFieldResponse returns the current pin: an edit form
        // that could not read it back would silently unpin the field on any unrelated save.
        var update = await RunUpdateAsync(
            CustomFieldValueType.EntityReference,
            submittedTarget: null,
            existingTarget: StaffKey
        );

        update.Result.IsSuccess.Should().BeTrue();
        update.Entity.ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task Update_AllowsRePointingAPinnedField()
    {
        // Not refused even for a field that already holds values. Each stored row keeps its own target
        // key, so nothing already written becomes wrong; the new pin constrains the NEXT write only.
        // Refusing would mean an admin could never correct a mis-pinned field without deleting real
        // data first.
        var update = await RunUpdateAsync(
            CustomFieldValueType.EntityReference,
            submittedTarget: UserKey,
            existingTarget: StaffKey
        );

        update.Result.IsSuccess.Should().BeTrue();
        update.Entity.ReferenceTargetEntityTypeKey.Should().Be(UserKey);
    }
}
