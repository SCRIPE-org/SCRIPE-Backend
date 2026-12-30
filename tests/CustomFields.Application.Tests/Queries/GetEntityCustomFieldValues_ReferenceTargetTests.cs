using System;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// Wave 4 follow-up: the values READ response carries the entity type a reference field's picker should
/// offer, so a client can call <c>GET /api/v1/entity-lookup/{entityTypeKey}</c> without guessing.
///
/// <para>
/// WHY THIS NEEDS THE QUERY HANDLER AND NOT JUST THE VALUE-TYPE HANDLER. <c>ReferenceTargetPinTests</c>
/// already proves <c>ResolveTargetEntityTypeKey</c> returns the right key. What it cannot prove is that
/// the read path calls it — and the failure mode of not calling it is invisible: the response property
/// simply takes its default of null, which is a legal value meaning "unpinned", so nothing throws and
/// no other test fails. The frontend symptom would be a picker that silently keeps guessing, which is
/// the exact gap this change exists to close.
/// </para>
///
/// <para>
/// THE EMPTY-FIELD CASE IS THE POINT, so every test here reads a record with NO stored value. A
/// populated reference already carries its own target type inside <c>Value</c>; a field that has never
/// been filled in carries nothing, which is precisely when a picker has to be told what to offer.
/// </para>
/// </summary>
public sealed class GetEntityCustomFieldValues_ReferenceTargetTests
{
    private const string OwnerTypeKey = "contacts.person";
    private const string StaffKey = "hrms.staff-member";
    private const string UserKey = "identity.customer-account";

    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes =
        new Core.Application.Services.EntityTypeRegistry();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly IModuleFeatureProvider _featureProvider =
        Substitute.For<IModuleFeatureProvider>();
    private readonly CustomFieldsCutoverOptions _cutoverOptions = new();

    private readonly GetEntityCustomFieldValuesQueryHandler _handler;

    public GetEntityCustomFieldValues_ReferenceTargetTests()
    {
        _entityTypes.Register(OwnerTypeKey, "Contacts", "Contact Person", "الشخص", "person-profiles");
        _entityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", "staff-members");
        _entityTypes.Register(
            UserKey,
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );

        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>());

        // Real registry with the REAL reference handlers: the whole assertion is that the read path and
        // the write path resolve the target type through one shared helper, so substituting the handler
        // would only assert that the query handler calls what the test told it to call.
        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new EntityReferenceValueTypeHandler(
                    _l,
                    _entityTypes,
                    _idEncryption,
                    Substitute.For<IEntityReadAuthorizer>()
                ),
                new UserReferenceValueTypeHandler(
                    _l,
                    _entityTypes,
                    _idEncryption,
                    Substitute.For<IEntityReadAuthorizer>()
                ),
            }
        );

        _handler = new GetEntityCustomFieldValuesQueryHandler(
            _definitions,
            _values,
            _entityFieldValues,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _l,
            _featureChecker,
            Options.Create(_cutoverOptions),
            new[] { _featureProvider },
            registry,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            new FieldVisibilityEvaluator()
        );
    }

    /// <summary>
    /// The create-form shape: no owner id, so no values are loaded at all and every field comes back
    /// empty. Exactly the state in which a picker has nothing but this metadata to go on.
    /// </summary>
    private void GivenDefinitions(params CustomField[] definitions) =>
        _definitions
            .GetActiveByEntityTypeAsync(OwnerTypeKey, Arg.Any<CancellationToken>())
            .Returns(definitions.ToList());

    private static CustomField Field(
        string key,
        CustomFieldValueType valueType,
        string? pin = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = OwnerTypeKey,
            Key = key,
            LabelEn = key,
            ValueType = valueType,
            ReferenceTargetEntityTypeKey = pin,
            IsActive = true,
        };

    private async Task<
        IReadOnlyList<CustomFields.Application.DTOs.EntityCustomFieldValueResponse>
    > ReadAsync()
    {
        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery(OwnerTypeKey, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    [Fact]
    public async Task Read_ShouldReportThePinnedTargetType_ForAnEmptyReferenceField()
    {
        GivenDefinitions(
            Field("line_manager", CustomFieldValueType.EntityReference, pin: StaffKey)
        );

        var response = await ReadAsync();

        response.Should().HaveCount(1);
        response[0].Value.Should().BeNull("the create-form shape loads no values");
        response[0].ReferenceTargetEntityTypeKey.Should().Be(StaffKey);
    }

    [Fact]
    public async Task Read_ShouldReportTheCanonicalKey_ForAPinStoredInAnotherCasing()
    {
        // A pin written before the definition-time gate normalized casing must still produce a key the
        // client can put straight into the lookup route.
        GivenDefinitions(
            Field("line_manager", CustomFieldValueType.EntityReference, pin: "HRMS.Staff-Member")
        );

        (await ReadAsync())[0].ReferenceTargetEntityTypeKey.Should().Be(StaffKey);
    }

    [Fact]
    public async Task Read_ShouldReportNull_ForAnUnpinnedEntityReferenceField()
    {
        // Honest, not a defect: any registered type is a legal EntityReference target, so there is
        // genuinely nothing to offer and the client has to keep naming the type per value.
        GivenDefinitions(Field("related_record", CustomFieldValueType.EntityReference, pin: null));

        (await ReadAsync())[0].ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task Read_ShouldReportIdentityUser_ForAnUnpinnedUserReferenceField()
    {
        // No configuration at all, and the client still gets a usable answer, because UserReference's
        // allowlist has exactly one member. This is what makes the response uniform: a client reads one
        // property and never needs to special-case the value type.
        GivenDefinitions(Field("assigned_to", CustomFieldValueType.UserReference, pin: null));

        (await ReadAsync())[0].ReferenceTargetEntityTypeKey.Should().Be(UserKey);
    }

    [Fact]
    public async Task Read_ShouldReportNull_ForEveryNonReferenceValueType()
    {
        // The property is meaningful only for a type that targets something. Reporting anything here
        // would invite a client to render a record picker for a text box.
        GivenDefinitions(Field("nickname", CustomFieldValueType.Text));

        (await ReadAsync())[0].ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task Read_ShouldReportTheTargetPerField_NotOncePerRequest()
    {
        // Two reference fields on one entity type, pinned differently, plus a non-reference field. A
        // resolution hoisted out of the per-definition loop would give all three the same answer.
        GivenDefinitions(
            Field("line_manager", CustomFieldValueType.EntityReference, pin: StaffKey),
            Field("assigned_to", CustomFieldValueType.UserReference),
            Field("nickname", CustomFieldValueType.Text)
        );

        var response = await ReadAsync();

        response
            .Single(r => r.Key == "line_manager")
            .ReferenceTargetEntityTypeKey.Should()
            .Be(StaffKey);
        response
            .Single(r => r.Key == "assigned_to")
            .ReferenceTargetEntityTypeKey.Should()
            .Be(UserKey);
        response.Single(r => r.Key == "nickname").ReferenceTargetEntityTypeKey.Should().BeNull();
    }

    [Fact]
    public async Task Read_ShouldStillReportTheTargetType_ForAFieldAVisibilityRuleHides()
    {
        // A hidden field's VALUE is withheld; its SHAPE still travels, exactly as its visibility rules
        // do. The client has to be able to render the control the moment a rule reveals it -- and with
        // no owner id every conditional field evaluates to hidden, which is the create-form state where
        // a picker is needed most.
        var operand = Field("employment_type", CustomFieldValueType.Text);
        var target = Field("line_manager", CustomFieldValueType.EntityReference, pin: StaffKey);
        GivenDefinitions(operand, target);

        _visibilityRules
            .LoadAsync(Arg.Any<IReadOnlyList<CustomField>>(), null, Arg.Any<CancellationToken>())
            .Returns(
                new List<FieldVisibilityRuleInput>
                {
                    new(
                        TargetFieldKey: "line_manager",
                        ExpressionJson: """{"version":1,"visibleWhen":{"fieldKey":"employment_type","operator":"equals","value":"staff"}}""",
                        Priority: 0,
                        RuleId: Guid.NewGuid(),
                        RuleType: FieldVisibilityRuleType.Context
                    ),
                }
            );

        var response = await ReadAsync();
        var hidden = response.Single(r => r.Key == "line_manager");

        hidden
            .IsHidden.Should()
            .BeTrue("no owner id means the operand is null, so the rule hides it");
        hidden.Value.Should().BeNull();
        hidden.ReferenceTargetEntityTypeKey.Should().Be(StaffKey);
    }
}
