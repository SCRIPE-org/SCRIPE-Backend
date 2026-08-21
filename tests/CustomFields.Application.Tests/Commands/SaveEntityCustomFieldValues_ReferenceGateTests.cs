using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// Wave 4. The reference write gate, exercised through the COMMAND HANDLER rather than through the
/// value-type handler directly — and that distinction is the entire reason this file exists.
///
/// <para>
/// <c>EntityReferenceValueTypeHandlerTests</c> already proves that
/// <c>ValidateReferenceAsync</c> refuses a target the caller cannot read. What it cannot prove is that
/// anything ever CALLS it. The authorization lives behind an optional interface, so deleting the
/// six-line <c>if (handler is IReferenceValidatingValueTypeHandler …)</c> block from
/// <see cref="SaveEntityCustomFieldValuesCommandHandler"/> leaves every other test in this solution
/// green while restoring the exact hole the gate exists to close: a caller storing a pointer to a
/// record they may not read, and reading its name back through the resolve endpoint afterwards. A
/// check nothing invokes is decoration, so this file invokes it the way production does.
/// </para>
///
/// <para>
/// The registry is built with the REAL <see cref="EntityReferenceValueTypeHandler"/>, not a stand-in
/// implementing the marker interface, for the same reason the sibling save tests use real value-type
/// handlers: a fake would only assert that the handler calls what the test told it to call.
/// </para>
/// </summary>
public sealed class SaveEntityCustomFieldValues_ReferenceGateTests
{
    private const string OwnerTypeKey = "party.person";
    private const string TargetTypeKey = "hrms.staff-member";

    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = new Core.Application.Services.EntityTypeRegistry();
    private readonly IEntityExistenceRegistry _existence = Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFieldVersionRepository _fieldVersions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions = Substitute.For<IFieldOptionRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues = Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions =
        Substitute.For<IEntityFieldValueOptionRepository>();
    private readonly IFieldVisibilityRuleLoader _visibilityRules = Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly IEntityReadAuthorizer _readAuthorizer = Substitute.For<IEntityReadAuthorizer>();

    private readonly SaveEntityCustomFieldValuesCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid TargetId = Guid.NewGuid();
    private static readonly Guid DefinitionId = Guid.NewGuid();

    public SaveEntityCustomFieldValues_ReferenceGateTests()
    {
        _entityTypes.Register(OwnerTypeKey, "PartyKernel", "Party Person", "الشخص", "party-people");
        _entityTypes.Register(TargetTypeKey, "Hrms", "Staff Member", "الموظف", "staff-members");

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(c => "enc:" + c.Arg<Guid>());
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(c =>
        {
            var raw = c.Arg<string>();
            return raw is not null && raw.StartsWith("enc:", StringComparison.Ordinal)
                && Guid.TryParse(raw[4..], out var id)
                    ? id
                    : (Guid?)null;
        });

        var registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new EntityReferenceValueTypeHandler(_l, _entityTypes, _idEncryption, _readAuthorizer),
        });

        _handler = new SaveEntityCustomFieldValuesCommandHandler(
            _definitions, _values, _entityTypes, _existence, _currentUser, _idEncryption, _unitOfWork, _l,
            _fieldVersions, _fieldOptions, _entityFieldValues, _entityFieldValueOptions, registry,
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(_currentUser, NullLogger<CustomFieldRestrictionResolver>.Instance),
            _visibilityRules,
            new FieldVisibilityEvaluator());

        // The caller may update this owner record: the OWNER-side gate passes. Everything this file
        // asserts is therefore about the TARGET-side gate, which is the point -- permission to edit
        // the record holding the reference is not permission to point it anywhere.
        _currentUser.HasPermission("party-people.update").Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _existence.ExistsAsync(OwnerTypeKey, OwnerId, TenantId, Arg.Any<CancellationToken>()).Returns(true);

        _definitions.GetActiveByEntityTypeAsync(OwnerTypeKey, Arg.Any<CancellationToken>())
            .Returns(new List<CustomField>
            {
                new()
                {
                    Id = DefinitionId, EntityTypeKey = OwnerTypeKey, Key = "line_manager",
                    LabelEn = "Line Manager", ValueType = CustomFieldValueType.EntityReference,
                    IsActive = true,
                },
            });
        _values.GetByOwnerAsync(OwnerTypeKey, OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomFieldValue>());

        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>());
        _fieldOptions.GetByVersionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldOption>());
        _entityFieldValues.GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValueOption>());
    }

    private SaveEntityCustomFieldValuesCommand Command(object? value) =>
        new(OwnerTypeKey, "enc:" + OwnerId, new Dictionary<string, object?> { ["line_manager"] = value });

    private static EntityReferenceInput Reference(Guid targetId) =>
        new(TargetTypeKey, "enc:" + targetId);

    [Fact]
    public async Task Save_ShouldRefuseAReferenceToARecordTheCallerCannotRead()
    {
        // THE TEST THAT KILLS DELETING THE GATE FROM THE COMMAND HANDLER. The caller may update this
        // party person -- that gate passed in the constructor -- but may not read the staff member
        // they are pointing at.
        _readAuthorizer.CanReadAsync(TargetTypeKey, TargetId, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(Command(Reference(TargetId)), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        // Nothing was written, and the refusal is the whole request: a half-applied save that stored
        // every other field but silently dropped this one would be worse than either outcome.
        await _values.DidNotReceive().AddAsync(Arg.Any<CustomFieldValue>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_ShouldStoreTheTargetPair_WhenTheCallerMayReadTheTarget()
    {
        CustomFieldValue? written = null;
        _readAuthorizer.CanReadAsync(TargetTypeKey, TargetId, Arg.Any<CancellationToken>()).Returns(true);
        await _values.AddAsync(Arg.Do<CustomFieldValue>(v => written = v), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(Command(Reference(TargetId)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        written.Should().NotBeNull();
        written!.ValueTargetEntityTypeKey.Should().Be(TargetTypeKey);
        // The DECRYPTED id in the column: the database has to hold a real foreign key that another
        // module's rows can be joined to, not the opaque wire string.
        written.ValueTargetEntityId.Should().Be(TargetId);
    }

    [Fact]
    public async Task Save_ShouldNotAuthorizeAnythingWhenTheReferenceIsBeingCleared()
    {
        // Clearing a reference must not require permission on whatever it used to point at -- an
        // admin who lost access to Hrms must still be able to blank the field rather than being
        // locked out of saving the record at all. The gate sits inside the not-empty branch, and this
        // is what pins it there.
        var result = await _handler.Handle(Command(null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _readAuthorizer.DidNotReceive()
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_ShouldRefuseAnUnregisteredTargetTypeBeforeAuthorizingAnything()
    {
        // Ordering, pinned. An unregistered key has no permission resource, so there is nothing for
        // the authorization step to hold the caller to -- reaching it at all would mean authorizing
        // against a resource string built from unvalidated input.
        var result = await _handler.Handle(
            Command(new EntityReferenceInput("not.a.registered.key", "enc:" + TargetId)),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
        await _readAuthorizer.DidNotReceive()
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
