using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.VisibilityRules;

/// <summary>
/// The configuration-time guards — Wave 5 row 5.3 slice 5.
///
/// These are the whole reason row 5.3 is coherent. Each one refuses a configuration that cannot be made
/// correct later: refusing at SAVE time instead would produce either a record nobody can save or a rule
/// that silently enforces nothing, and both are discovered by a user rather than by the administrator
/// who caused them.
///
/// R3a is the one to read carefully. Its absence is invisible in every obvious test, because the
/// counterexample needs a two-edge chain on a perfectly acyclic rule graph.
/// </summary>
public sealed class FieldVisibilityRuleValidatorTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldVisibilityRuleLoader _ruleLoader =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly IFieldRestrictionQuery _fieldRestrictions =
        Substitute.For<IFieldRestrictionQuery>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly FieldVisibilityRuleValidator _sut;

    private static readonly Guid StatusId = Guid.Parse("dddddddd-0000-0000-0000-000000000001");
    private static readonly Guid ReasonId = Guid.Parse("dddddddd-0000-0000-0000-000000000002");
    private static readonly Guid NotesId = Guid.Parse("dddddddd-0000-0000-0000-000000000003");

    public FieldVisibilityRuleValidatorTests()
    {
        _sut = new FieldVisibilityRuleValidator(
            _definitions,
            _ruleLoader,
            _fieldRestrictions,
            _entityTypes,
            _l
        );

        _entityTypes
            .Get("party.person")
            .Returns(
                new EntityTypeItem(
                    "party.person",
                    "PartyKernel",
                    "Party Person",
                    "الشخص",
                    "party-people"
                )
            );
        _definitions
            .GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { Status(), Reason(), Notes() });
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        _ruleLoader
            .LoadAsync(
                Arg.Any<IReadOnlyList<CustomField>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRuleInput>());
    }

    private static CustomField Status() =>
        new()
        {
            Id = StatusId,
            EntityTypeKey = "party.person",
            Key = "status",
            LabelEn = "Status",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
        };

    private static CustomField Reason(bool required = false) =>
        new()
        {
            Id = ReasonId,
            EntityTypeKey = "party.person",
            Key = "reason",
            LabelEn = "Reason",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
            IsRequired = required,
        };

    private static CustomField Notes() =>
        new()
        {
            Id = NotesId,
            EntityTypeKey = "party.person",
            Key = "notes",
            LabelEn = "Notes",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
        };

    private static string Expression(
        string operandKey,
        string op = "equals",
        string? value = "\"x\""
    )
    {
        var v = value is null ? "" : ",\"value\":" + value;
        return "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\""
            + operandKey
            + "\",\"operator\":\""
            + op
            + "\""
            + v
            + "}}";
    }

    private Task<Error?> Validate(
        CustomField target,
        string? expression,
        FieldVisibilityRuleType type = FieldVisibilityRuleType.Context,
        Guid? excludeRuleId = null
    ) => _sut.ValidateAsync(type, target, expression, excludeRuleId);

    private void ExistingRules(params FieldVisibilityRuleInput[] rules) =>
        _ruleLoader
            .LoadAsync(
                Arg.Any<IReadOnlyList<CustomField>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(rules.ToList());

    [Fact]
    public async Task Validate_ShouldAccept_AWellFormedRule()
    {
        (await Validate(Reason(), Expression("status"))).Should().BeNull();
    }

    [Theory]
    [InlineData(FieldVisibilityRuleType.Permission)]
    [InlineData(FieldVisibilityRuleType.Role)]
    public async Task Validate_ShouldRefuseCallerDrivenRuleTypes(FieldVisibilityRuleType type)
    {
        // Ruling R1. These ask "may THIS CALLER see the field", which field-level security already
        // answers everywhere with mutation-tested guards. Accepting them would stand up a second
        // mechanism for one question with no defined precedence between the two.
        var error = await Validate(Reason(), Expression("status"), type);

        error.Should().NotBeNull();
        error!.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Validate_ShouldRefuseAnUnreadableExpression()
    {
        // Refused while the administrator is present. Stored, it would HIDE its field at runtime --
        // safe, because values are preserved, but completely mystifying to whoever reports the field
        // missing.
        (await Validate(Reason(), "{ not json"))
            .Should()
            .NotBeNull();
        (await Validate(Reason(), null)).Should().NotBeNull();
        (
            await Validate(
                Reason(),
                "{\"version\":99,\"visibleWhen\":{\"fieldKey\":\"status\","
                    + "\"operator\":\"equals\",\"value\":\"x\"}}"
            )
        )
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldRefuseASelfReferencingRule()
    {
        // Ruling R8. "Show reason when reason = x" is not merely useless, it is unreasonable about: the
        // field's own value would decide whether the field is shown.
        (await Validate(Reason(), Expression("reason")))
            .Should()
            .NotBeNull();
        // Case-insensitively, because that is how every key comparison in this feature works.
        (await Validate(Reason(), Expression("REASON")))
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldRefuseHidingARequiredField()
    {
        // Ruling R6. The save path demands a value for a required field and a hidden field cannot be
        // supplied by the client, so the record would be permanently unsavable. Same reasoning as Tier
        // 1's required-versus-restricted guard.
        (await Validate(Reason(required: true), Expression("status")))
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldRefuseAnOperandThatIsNotARealActiveField()
    {
        // A typo is not caught at evaluation time: an unresolvable operand reads as ABSENT, which never
        // satisfies a comparison, so the target would be hidden on every record with no indication why.
        (await Validate(Reason(), Expression("stauts")))
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldRefuseAnOperandRestrictedByFieldLevelSecurity()
    {
        // Ruling R7, and it is load-bearing rather than hygiene: the server holds restricted values in
        // memory on the read path, so evaluating over them would make the dependent field's presence an
        // oracle for a value the caller must not see -- while evaluating over the filtered set instead
        // would make a presentation outcome vary by caller.
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync("party-people", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "status" });

        (await Validate(Reason(), Expression("status"))).Should().NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldNotBlockOnAnUnresolvablePermissionResource()
    {
        // The ONE guard here that fails open, and only because it is the only one depending on a
        // cross-module lookup that can legitimately be unresolvable. Ruling R18: the in-module
        // invariants deliberately do NOT inherit this escape hatch.
        _entityTypes.Get("party.person").Returns((EntityTypeItem?)null);

        (await Validate(Reason(), Expression("status"))).Should().BeNull();
        await _fieldRestrictions
            .DidNotReceive()
            .GetFieldsRestrictedByAnyoneAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Validate_ShouldRefuseChaining_WhenTheOperandIsItselfARuleTarget()
    {
        // RULING R3a, DIRECTION (a). Without it, a hidden operand would be SKIPPED on save, so its
        // post-merge value would diverge from the value committed, and this rule would be decided
        // against a record state that never existed. Acyclicity does not prevent that.
        ExistingRules(
            new FieldVisibilityRuleInput("status", Expression("notes"), 0, Guid.NewGuid())
        );

        var error = await Validate(Reason(), Expression("status"));

        error.Should().NotBeNull();
        error!.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Validate_ShouldRefuseChaining_WhenTheTargetIsAlreadyAnotherRulesOperand()
    {
        // RULING R3a, DIRECTION (b). Making this field hideable would break the OTHER rule's
        // correctness, not this one's -- which is why the guard has to look both ways.
        ExistingRules(
            new FieldVisibilityRuleInput("notes", Expression("reason"), 0, Guid.NewGuid())
        );

        (await Validate(Reason(), Expression("status"))).Should().NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldLetARuleReSaveItself()
    {
        // Without the exclusion, editing a rule would conflict with its own stored copy -- every update
        // would fail on the second save.
        var ruleId = Guid.NewGuid();
        ExistingRules(new FieldVisibilityRuleInput("notes", Expression("reason"), 0, ruleId));

        (await Validate(Reason(), Expression("status"), excludeRuleId: ruleId)).Should().BeNull();
    }

    [Fact]
    public async Task Validate_ShouldCapTheRulesPerField()
    {
        // Ruling R17. Rules are evaluated on the hottest read path, once per record per rule, and this
        // module has no quota mechanism to bound them otherwise.
        ExistingRules(
            Enumerable
                .Range(0, FieldVisibilityRuleValidator.MaxRulesPerField)
                .Select(i => new FieldVisibilityRuleInput(
                    "reason",
                    Expression("status"),
                    i,
                    Guid.NewGuid()
                ))
                .ToArray()
        );

        (await Validate(Reason(), Expression("status"))).Should().NotBeNull();
    }

    [Fact]
    public async Task Validate_ShouldNotCountOtherFieldsRulesTowardTheCap()
    {
        // The cap is per field, not per entity type. Counting every rule on the type would make one
        // busy field starve every other.
        ExistingRules(
            Enumerable
                .Range(0, FieldVisibilityRuleValidator.MaxRulesPerField)
                .Select(i => new FieldVisibilityRuleInput(
                    "notes",
                    Expression("status"),
                    i,
                    Guid.NewGuid()
                ))
                .ToArray()
        );

        (await Validate(Reason(), Expression("status"))).Should().BeNull();
    }
}
