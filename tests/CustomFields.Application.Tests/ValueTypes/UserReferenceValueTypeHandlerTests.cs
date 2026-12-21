using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Wave 4. UserReference INHERITS <see cref="EntityReferenceValueTypeHandlerTests"/> and re-runs every
/// one of its cases against the derived handler, retargeted at <c>identity.customer-account</c>. That is the point
/// rather than an economy: <see cref="UserReferenceValueTypeHandler"/> overrides three members and
/// inherits the rest, so the risk is not that its allowlist is wrong but that an override silently
/// breaks a shared behaviour — the encrypted round trip, the dangling-target projection, or the
/// authorization gate. Re-running the parent suite is what would catch that; a fresh file asserting
/// only the allowlist would not.
///
/// <para>
/// What is added below is only what is genuinely different: the allowlist itself, in both directions.
/// </para>
/// </summary>
public sealed class UserReferenceValueTypeHandlerTests : EntityReferenceValueTypeHandlerTests
{
    protected override EntityReferenceValueTypeHandler CreateHandler() =>
        new UserReferenceValueTypeHandler(Localizer, EntityTypes, IdEncryption, ReadAuthorizer);

    protected override CustomFieldValueType ExpectedType => CustomFieldValueType.UserReference;

    protected override string AllowedKey => UserKey;

    [Fact]
    public void AllowedTargetKeys_ShouldBeExactlyIdentityUser()
    {
        // Pinned as a LIST, not just "contains identity.customer-account". Every key admitted here is a key whose
        // tenant-scoping guarantees have to have been checked, and the three deliberately excluded
        // ones each fail that check for a documented reason -- identity.admin most sharply, because
        // Admin.TenantId is nullable and a super admin sits outside every tenant filter. A one-line
        // addition to this list is exactly the change that must not pass unnoticed.
        UserReferenceValueTypeHandler
            .AllowedTargetKeys.Should()
            .BeEquivalentTo(["identity.customer-account"]);
    }

    [Fact]
    public void Validate_ShouldRejectARegisteredTypeThatIsNotAUser()
    {
        // hrms.staff-member is registered, permitted, and a perfectly legal EntityReference target --
        // the parent suite proves that. It is still refused here, which is the whole difference
        // between the two types: a field typed UserReference must not end up holding a staff record.
        var id = System.Guid.NewGuid();

        var result = CreateHandler()
            .Validate(new EntityReferenceInput(StaffKey, "enc:" + id), Definition("assigned_to"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Validate_ShouldRejectIdentityTheme_TheUntenantedIdentityType()
    {
        // Registered, and in the identity namespace, so a naive "starts with identity." allowlist
        // would admit it. It must not be: a LoginTheme is a shared marketplace catalog row with NO
        // tenant scoping at all, which means an existence check on it can answer "this row exists"
        // without ever answering "in your tenant". IdentityEntityExistenceChecker's own comment names
        // this exact wave as the moment that becomes load-bearing.
        var id = System.Guid.NewGuid();

        var result = CreateHandler()
            .Validate(
                new EntityReferenceInput("identity.theme", "enc:" + id),
                Definition("assigned_to")
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public void Descriptor_ShouldHaveItsOwnLabelKey_DistinctFromEntityReference()
    {
        var user = CreateHandler().Descriptor;
        var generic = new EntityReferenceValueTypeHandler(
            Localizer,
            EntityTypes,
            IdEncryption,
            ReadAuthorizer
        ).Descriptor;

        user.LabelKey.Should().Be("customField.valueTypes.userReference");
        user.LabelKey.Should().NotBe(generic.LabelKey);
        // Same control, different label -- see the handler's own doc comment for why no "user-select"
        // FieldConfigType is invented here.
        user.FieldConfigType.Should().Be(generic.FieldConfigType);
    }
}
