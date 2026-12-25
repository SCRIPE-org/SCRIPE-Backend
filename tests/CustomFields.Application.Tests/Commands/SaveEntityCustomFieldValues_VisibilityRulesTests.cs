using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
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
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

/// <summary>
/// Write-side visibility rules — Wave 5 row 5.3 slice 3.
///
/// A separate file from <c>SaveEntityCustomFieldValuesCommandHandlerTests</c> because it needs a
/// two-field fixture (an operand and a dependent) where that file's whole harness is built around one
/// field called <c>shirt_size</c>.
///
/// THE INVARIANT EVERY TEST HERE DEFENDS
/// ------------------------------------
/// A field hidden by a rule keeps its stored value. The save is a FULL REPLACE — a key absent from the
/// body clears that field — so "hidden" has to mean "out of the replace set entirely", not merely
/// "omitted". Three of the tests below are the three ways a client can reach the same field, and all
/// three must preserve: absent, explicit null, and an explicit value.
/// </summary>
public sealed class SaveEntityCustomFieldValues_VisibilityRulesTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions =
        Substitute.For<IEntityFieldValueOptionRepository>();
    private readonly IFieldVisibilityRuleRepository _rules =
        Substitute.For<IFieldVisibilityRuleRepository>();

    private readonly SaveEntityCustomFieldValuesCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid StatusFieldId = Guid.NewGuid();
    private static readonly Guid ReasonFieldId = Guid.NewGuid();
    private static readonly Guid ReasonVersionId = Guid.NewGuid();
    private static readonly Guid StatusVersionId = Guid.NewGuid();

    public SaveEntityCustomFieldValues_VisibilityRulesTests()
    {
        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
                new MultiSelectValueTypeHandler(_l),
            }
        );

        _handler = new SaveEntityCustomFieldValuesCommandHandler(
            _definitions,
            _values,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _unitOfWork,
            _l,
            _fieldVersions,
            _fieldOptions,
            _entityFieldValues,
            _entityFieldValueOptions,
            registry,
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            // The REAL loader over the substituted repositories, so these tests still exercise
            // the FieldVersion -> CustomField.Key translation rather than mocking it away.
            new FieldVisibilityRuleLoader(_fieldVersions, _rules),
            // The REAL evaluator. It is a pure function, so substituting it would make every
            // assertion below a statement about the mock rather than about the behaviour.
            new FieldVisibilityEvaluator()
        );

        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem(
                    "contacts.person",
                    "Contacts",
                    "Party Person",
                    "الشخص",
                    "person-profiles"
                )
            );
        _currentUser.HasPermission("person-profiles.update").Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(OwnerId);
        _existence
            .ExistsAsync("contacts.person", OwnerId, TenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        // Both fields have a Published FieldVersion twin. Rules hang off FieldVersion, so a twin is a
        // precondition for a rule to exist at all -- ruling R2a refuses rule creation without one.
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = ReasonVersionId,
                        FieldDefinitionId = ReasonFieldId,
                        VersionNumber = 1,
                        Status = FieldVersionStatus.Published,
                        ValueType = CustomFieldValueType.Text,
                    },
                    new()
                    {
                        Id = StatusVersionId,
                        FieldDefinitionId = StatusFieldId,
                        VersionNumber = 1,
                        Status = FieldVersionStatus.Published,
                        ValueType = CustomFieldValueType.Text,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EntityFieldValueOption>());
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVisibilityRule>());
    }

    private static SaveEntityCustomFieldValuesCommand Command(Dictionary<string, object?> values) =>
        new("contacts.person", "encrypted-owner-id", values);

    /// <summary>"status" (the operand) and "reason" (the rule's target), both optional Text.</summary>
    private void SetUpFields(bool reasonRequired = false)
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = StatusFieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "status",
                        LabelEn = "Status",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                        // SortOrder puts the OPERAND first, which is the ordering that would expose an
                        // inline (non-pre-pass) evaluation reading an already-mutated row.
                        SortOrder = 0,
                    },
                    new()
                    {
                        Id = ReasonFieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "reason",
                        LabelEn = "Termination Reason",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                        IsRequired = reasonRequired,
                        SortOrder = 1,
                    },
                }
            );
    }

    /// <summary>Seeds stored values for both fields and returns the two tracked rows.</summary>
    private (ValueEntity Status, ValueEntity Reason) SetUpStoredValues(
        string? status,
        string? reason
    )
    {
        var statusRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = StatusFieldId,
            TenantId = TenantId,
            ValueText = status,
        };
        var reasonRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = ReasonFieldId,
            TenantId = TenantId,
            ValueText = reason,
        };
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { statusRow, reasonRow });
        return (statusRow, reasonRow);
    }

    /// <summary>A rule making "reason" visible only when "status" equals the given value.</summary>
    private void RuleReasonVisibleWhenStatusEquals(string comparand)
    {
        SetRules(
            new FieldVisibilityRule
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = ReasonVersionId,
                RuleType = FieldVisibilityRuleType.Context,
                ExpressionJson =
                    "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"status\",\"operator\":\"equals\","
                    + "\"value\":\""
                    + comparand
                    + "\"}}",
                Priority = 0,
            }
        );
    }

    private void SetRules(params FieldVisibilityRule[] rules) =>
        _rules
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(rules.ToList());

    // ── The three ways a client reaches a hidden field. All three must preserve. ────────────────

    [Fact]
    public async Task Handle_ShouldPreserveAHiddenValue_WhenTheKeyIsAbsent()
    {
        // The ordinary case: the client did not render the field, so it is not in the body. Without
        // the skip, full-replace semantics clear it.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().Be("resigned");
    }

    [Fact]
    public async Task Handle_ShouldPreserveAHiddenValue_WhenTheKeyIsPresentButExplicitlyNull()
    {
        // THE TRAP THIS SLICE EXISTS FOR. The frontend's payload builder sends an explicit null for
        // any rendered-but-empty field, and `hasIncomingValue` is a plain key-presence test -- so an
        // explicit null IS an incoming value. Preserving only on ABSENCE would let any client that
        // renders a hidden field destroy the value.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active", ["reason"] = null }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().Be("resigned");
    }

    [Fact]
    public async Task Handle_ShouldIgnoreNotReject_AnExplicitWriteToAHiddenField()
    {
        // Deliberately DIFFERENT from the restricted-field handling, which 403s the whole request.
        // Field-level security is a security boundary and must fail loudly; a visibility rule is
        // presentation, and failing the save would turn a display preference into an outage for every
        // client that submits its whole form model.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active", ["reason"] = "attacker value" }),
            CancellationToken.None
        );

        // A success Result in this codebase still carries a default Error instance, so IsFailure is
        // the meaningful assertion -- and SaveChanges proves the request COMMITTED rather than being
        // rejected the way a restricted-key write is.
        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        reason.ValueText.Should().Be("resigned");
    }

    // ── Post-merge evaluation, both directions (ruling R3). ─────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldWriteTheDependent_WhenTheSameRequestTurnsTheOperandOn()
    {
        // THE REVEAL CASE, and the reason evaluation is post-merge rather than against stored values.
        // Evaluating against the STORED status ("active") would hide `reason` and silently discard the
        // value the user submitted in the very same save.
        SetUpFields();
        var (status, reason) = SetUpStoredValues(status: "active", reason: null);
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "terminated", ["reason"] = "redundancy" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        status.ValueText.Should().Be("terminated");
        reason.ValueText.Should().Be("redundancy");
    }

    [Fact]
    public async Task Handle_ShouldPreserveTheDependent_WhenTheSameRequestTurnsTheOperandOff()
    {
        // The mirror of the reveal case: the operand flips so the dependent becomes hidden, and the
        // client stops sending it. The stored value survives (decision PD-7), so flipping status back
        // recovers it.
        SetUpFields();
        var (status, reason) = SetUpStoredValues(status: "terminated", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        status.ValueText.Should().Be("active");
        reason.ValueText.Should().Be("resigned");
    }

    [Fact]
    public async Task Handle_ShouldStillClearAVisibleField_WhenItIsOmitted()
    {
        // Full replace is UNCHANGED for a visible field. Without this, "preserve" could be
        // over-applied and the ordinary clearing behaviour would silently disappear.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "terminated", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "terminated" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Visible and omitted -> cleared. The user saw an empty field and saved it empty.
        reason.ValueText.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldEvaluateAgainstTheStoredOperand_WhenTheRequestOmitsIt()
    {
        // The other half of post-merge: "request value if PRESENT, else the STORED value" -- never
        // "else empty". A restricted operand is omitted by every client (the read path strips it), so
        // treating absence as empty would flip visibility for exactly those callers.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "terminated", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        // `status` is absent, so its stored "terminated" decides: reason is VISIBLE, and being
        // omitted it clears. If absence were read as empty, reason would be hidden and preserved.
        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().BeNull();
    }

    // ── Degradation and interaction with the neighbouring controls. ─────────────────────────────

    [Fact]
    public async Task Handle_ShouldBehaveExactlyAsBefore_WhenThereAreNoRules()
    {
        // Regression guard on the pre-pass itself: with no rules, nothing is hidden and full replace
        // applies untouched. This is the state every pre-existing test in the sibling file runs in.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldHideAndPreserve_WhenTheRuleExpressionIsMalformed()
    {
        // Malformed rule -> hide, not ignore. Hiding is free because the value is preserved, whereas
        // ignoring would silently show a field an administrator asked to hide.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        SetRules(
            new FieldVisibilityRule
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = ReasonVersionId,
                RuleType = FieldVisibilityRuleType.Context,
                ExpressionJson = "{ not json",
                Priority = 0,
            }
        );

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().Be("resigned");
    }

    [Fact]
    public async Task Handle_ShouldNotConsultRules_WhenNoDefinitionHasAPublishedVersion()
    {
        // No twin -> no version ids -> no rule lookup at all. Safe because ruling R2a refuses rule
        // creation for a twin-less field, so "no version" genuinely means "no rules can exist".
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        // Visible, omitted, therefore cleared -- the pre-wave behaviour.
        reason.ValueText.Should().BeNull();
        // Not merely called with an empty set -- NEVER CALLED. The loader short-circuits as soon as no
        // definition has a Published version, so a twin-less entity type costs zero rule queries. Safe
        // because ruling R2a refuses rule creation for a twin-less field, making "no version" a
        // provable "no rules can exist" rather than an assumption.
        await _rules
            .DidNotReceive()
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldStillRejectAnExplicitWriteToARestrictedKey_WhenRulesAlsoApply()
    {
        // The two controls coexist and must not be merged. Field-level security still rejects, loudly,
        // even on a field a rule also governs -- merging the two sets at the rejection site would have
        // turned every legitimate save carrying a hidden field into a 403.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["person-profiles"] = new() { "reason" } }
        );

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active", ["reason"] = "x" }),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        reason.ValueText.Should().Be("resigned");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStillEnforceRequired_ForAHiddenField()
    {
        // Ruling R6 refuses required-and-ruled at CONFIGURATION time, in both directions, so this
        // combination is unreachable in a correctly-guarded system. The check is deliberately left in
        // FRONT of the hidden skip -- the opposite of where the restricted skip sits -- so that if
        // those guards are ever defeated the contradiction surfaces loudly instead of being silently
        // preserved. This test pins that placement.
        SetUpFields(reasonRequired: true);
        SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Handle_ShouldHideOnlyTheRulesTarget_NotTheOperand()
    {
        // A rule hides its TARGET. If the operand were also hidden, a save could never change the
        // thing that controls visibility -- the feature would be a one-way door.
        SetUpFields();
        var (status, _) = SetUpStoredValues(status: "active", reason: "resigned");
        RuleReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(
            Command(new() { ["status"] = "on leave" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        status.ValueText.Should().Be("on leave");
    }

    [Fact]
    public async Task Handle_ShouldHideAndPreserve_ForANonContextRuleType()
    {
        // Permission/Role rows are refused at creation (ruling R1), but that guard is application-only
        // -- RuleType has no CHECK constraint -- so a hand-inserted row can arrive. The expression here
        // is a VALID Context payload that WOULD be satisfied, so this fails if the type is ignored.
        SetUpFields();
        var (_, reason) = SetUpStoredValues(status: "active", reason: "resigned");
        SetRules(
            new FieldVisibilityRule
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = ReasonVersionId,
                RuleType = FieldVisibilityRuleType.Permission,
                ExpressionJson =
                    "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"status\",\"operator\":\"equals\","
                    + "\"value\":\"active\"}}",
                Priority = 0,
            }
        );

        var result = await _handler.Handle(
            Command(new() { ["status"] = "active" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        reason.ValueText.Should().Be("resigned");
    }
}
