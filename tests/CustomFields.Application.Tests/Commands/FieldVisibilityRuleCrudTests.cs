using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// CRUD for visibility rules — Wave 5 row 5.3 slice 5.
///
/// The semantic guards live in <c>FieldVisibilityRuleValidator</c> and are tested there; these cover
/// what only the handlers can do: resolving the field's Published version, tenant ownership, soft
/// deletion, and the shape the administration read returns.
/// </summary>
public sealed class FieldVisibilityRuleCrudTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldVersionRepository _versions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldVisibilityRuleRepository _rules =
        Substitute.For<IFieldVisibilityRuleRepository>();
    private readonly IFieldVisibilityRuleValidator _validator =
        Substitute.For<IFieldVisibilityRuleValidator>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly CreateFieldVisibilityRuleCommandHandler _create;
    private readonly UpdateFieldVisibilityRuleCommandHandler _update;
    private readonly DeleteFieldVisibilityRuleCommandHandler _delete;
    private readonly GetFieldVisibilityRulesQueryHandler _query;

    private static readonly Guid TenantId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000001");
    private static readonly Guid OtherTenantId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000002");
    private static readonly Guid FieldId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000010");
    private static readonly Guid VersionId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000020");
    private static readonly Guid RuleId = Guid.Parse("eeeeeeee-0000-0000-0000-000000000030");

    private const string Expr =
        "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"status\",\"operator\":\"equals\",\"value\":\"x\"}}";

    public FieldVisibilityRuleCrudTests()
    {
        _create = new CreateFieldVisibilityRuleCommandHandler(
            _definitions,
            _versions,
            _rules,
            _validator,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
        _update = new UpdateFieldVisibilityRuleCommandHandler(
            _rules,
            _versions,
            _definitions,
            _validator,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
        _delete = new DeleteFieldVisibilityRuleCommandHandler(
            _rules,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
        _query = new GetFieldVisibilityRulesQueryHandler(
            _definitions,
            _versions,
            _rules,
            _idEncryption,
            _l
        );

        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _idEncryption.TryDecrypt("enc-field").Returns(FieldId);
        _idEncryption.TryDecrypt("enc-rule").Returns(RuleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted");
        // Validator satisfied by default: these tests are about the handlers.
        _validator
            .ValidateAsync(
                Arg.Any<FieldVisibilityRuleType>(),
                Arg.Any<CustomField>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Error?)null);
    }

    private CustomField Field(Guid? tenantId = null) =>
        new()
        {
            Id = FieldId,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            Key = "reason",
            LabelEn = "Reason",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
        };

    private void PublishedVersionExists(int number = 1)
    {
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = VersionId,
                        FieldDefinitionId = FieldId,
                        VersionNumber = number,
                        Status = FieldVersionStatus.Published,
                        ValueType = CustomFieldValueType.Text,
                    },
                }
            );
        _versions
            .GetByIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(
                new FieldVersion
                {
                    Id = VersionId,
                    FieldDefinitionId = FieldId,
                    VersionNumber = number,
                    Status = FieldVersionStatus.Published,
                    ValueType = CustomFieldValueType.Text,
                }
            );
    }

    private void PublishedAndOpenDraftVersionExist()
    {
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = VersionId,
                        FieldDefinitionId = FieldId,
                        VersionNumber = 1,
                        Status = FieldVersionStatus.Published,
                        ValueType = CustomFieldValueType.Text,
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        FieldDefinitionId = FieldId,
                        VersionNumber = 2,
                        Status = FieldVersionStatus.Draft,
                        ValueType = CustomFieldValueType.Text,
                    },
                }
            );
        _versions
            .GetByIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(
                new FieldVersion
                {
                    Id = VersionId,
                    FieldDefinitionId = FieldId,
                    VersionNumber = 1,
                    Status = FieldVersionStatus.Published,
                    ValueType = CustomFieldValueType.Text,
                }
            );
    }

    private FieldVisibilityRule StoredRule(Guid? tenantId = null) =>
        new()
        {
            Id = RuleId,
            TenantId = tenantId ?? TenantId,
            FieldVersionId = VersionId,
            RuleType = FieldVisibilityRuleType.Context,
            ExpressionJson = Expr,
            Priority = 1,
        };

    // ── Create ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_ShouldAttachTheRuleToThePublishedVersion()
    {
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        FieldVisibilityRule? saved = null;
        await _rules.AddAsync(
            Arg.Do<FieldVisibilityRule>(r => saved = r),
            Arg.Any<CancellationToken>()
        );

        var result = await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 3),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        saved!.FieldVersionId.Should().Be(VersionId);
        saved.Priority.Should().Be(3);
        // Always Context regardless of what the request asked for -- the type is not a stored client
        // preference, it is the only type this build evaluates.
        saved.RuleType.Should().Be(FieldVisibilityRuleType.Context);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ShouldForceContext_EvenIfTheRequestAsksForAnotherRuleType()
    {
        // DEFENCE IN DEPTH, and it needed its own test: the earlier create tests use the command's
        // DEFAULT RuleType, which is Context -- so they cannot distinguish "hardcoded to Context" from
        // "copied from the request". A mutation swapping the hardcoded value for request.RuleType
        // survived them, which is exactly the kind of unproven guard this programme treats as absent.
        //
        // The validator is satisfied here on purpose. Ruling R1 already refuses non-Context types there,
        // so this asserts the SECOND line of defence: even with validation passed, the handler stores
        // only what this build can actually evaluate. A stored Permission row would hide its field at
        // runtime with no way for an administrator to see why from the rule list.
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        FieldVisibilityRule? saved = null;
        await _rules.AddAsync(
            Arg.Do<FieldVisibilityRule>(r => saved = r),
            Arg.Any<CancellationToken>()
        );

        await _create.Handle(
            new CreateFieldVisibilityRuleCommand(
                "enc-field",
                Expr,
                0,
                FieldVisibilityRuleType.Permission
            ),
            CancellationToken.None
        );

        saved!.RuleType.Should().Be(FieldVisibilityRuleType.Context);
    }

    [Fact]
    public async Task Create_ShouldStampTheCallersTenant_NotTheFieldsTenant()
    {
        // A platform-global field (TenantId null) is visible to every tenant. A tenant adding a rule to
        // one must NOT thereby write a rule that hides the field on everybody else's records -- which is
        // exactly what copying the field's TenantId would do.
        _definitions
            .GetByIdAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(Field(tenantId: null));
        PublishedVersionExists();
        FieldVisibilityRule? saved = null;
        await _rules.AddAsync(
            Arg.Do<FieldVisibilityRule>(r => saved = r),
            Arg.Any<CancellationToken>()
        );

        await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
            CancellationToken.None
        );

        saved!.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public async Task Create_ShouldRefuse_WhenTheFieldHasNoPublishedVersion()
    {
        // Ruling R2a. Every consumer treats a missing version as "skip", so a rule stored against
        // nothing would look configured and enforce nothing -- the worst failure available to a hiding
        // feature. Nothing self-heals a missing twin, hence a Conflict naming the backfill.
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());

        var result = await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        await _rules
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldVisibilityRule>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ShouldRefuse_WhenAnOpenDraftExistsAlongsideThePublishedVersion()
    {
        // A rule created here attaches to the Published version (Create_ShouldAttachTheRuleToThe
        // PublishedVersion above), never to the open draft -- so it would be silently orphaned the
        // moment that draft published and demoted the Published version to Deprecated. Refused
        // outright rather than left to happen.
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedAndOpenDraftVersionExist();

        var result = await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        await _rules
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldVisibilityRule>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ShouldIgnoreANonPublishedVersion()
    {
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = VersionId,
                        FieldDefinitionId = FieldId,
                        VersionNumber = 1,
                        Status = FieldVersionStatus.Draft,
                        ValueType = CustomFieldValueType.Text,
                    },
                }
            );

        var result = await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Create_ShouldReturnNotFound_ForAnUnknownOrUndecryptableField()
    {
        _idEncryption.TryDecrypt("garbage").Returns((Guid?)null);
        (
            await _create.Handle(
                new CreateFieldVisibilityRuleCommand("garbage", Expr, 0),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();

        _definitions
            .GetByIdAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns((CustomField?)null);
        (
            await _create.Handle(
                new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
                CancellationToken.None
            )
        )
            .IsFailure.Should()
            .BeTrue();
    }

    [Fact]
    public async Task Create_ShouldNotPersist_WhenTheValidatorRefuses()
    {
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        _validator
            .ValidateAsync(
                Arg.Any<FieldVisibilityRuleType>(),
                Arg.Any<CustomField>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Error.Validation(ErrorCodes.ValidationFailed, "nope"));

        var result = await _create.Handle(
            new CreateFieldVisibilityRuleCommand("enc-field", Expr, 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Update ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_ShouldApplyTheNewExpressionAndPriority()
    {
        var rule = StoredRule();
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        var stampBefore = rule.ConcurrencyStamp;

        var newExpr =
            "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"status\",\"operator\":\"isEmpty\"}}";
        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", newExpr, 9),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        rule.ExpressionJson.Should().Be(newExpr);
        rule.Priority.Should().Be(9);
        rule.ConcurrencyStamp.Should().NotBe(stampBefore);
    }

    [Fact]
    public async Task Update_ShouldRefuse_WhenAnOpenDraftExistsAlongsideThePublishedVersion()
    {
        var rule = StoredRule();
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedAndOpenDraftVersionExist();
        var stampBefore = rule.ConcurrencyStamp;

        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 9),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        rule.ConcurrencyStamp.Should().Be(stampBefore);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ShouldExcludeTheRuleBeingEditedFromTheChainingChecks()
    {
        // Without this, every second save of the same rule would fail against its own stored copy.
        var rule = StoredRule();
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();

        await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 0),
            CancellationToken.None
        );

        await _validator
            .Received(1)
            .ValidateAsync(
                Arg.Any<FieldVisibilityRuleType>(),
                Arg.Any<CustomField>(),
                Arg.Any<string?>(),
                RuleId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Update_ShouldNotTouchAnotherTenantsRule_AndShouldNotRevealIt()
    {
        var rule = StoredRule(tenantId: OtherTenantId);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        PublishedVersionExists();

        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 5),
            CancellationToken.None
        );

        // NotFound, not Forbidden: a Forbidden would confirm the row exists.
        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        rule.Priority.Should().Be(1);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        // The gap this closes: TenantId.HasValue is false for a platform-context caller, so the old
        // `_currentUser.TenantId.HasValue && rule.TenantId != _currentUser.TenantId` check short-circuited
        // to false and let ANY platform-context caller through unconditionally -- not just a Super Admin.
        // A null TenantId means "no tenant claim", not "trusted".
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        var rule = StoredRule(tenantId: null);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        PublishedVersionExists();

        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 5),
            CancellationToken.None
        );

        // NotFound, not Forbidden: same reasoning as the cross-tenant case -- a Forbidden would confirm
        // the row exists.
        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        rule.Priority.Should().Be(1);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var rule = StoredRule(tenantId: null);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();

        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 5),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        rule.Priority.Should().Be(5);
    }

    [Fact]
    public async Task Update_ShouldRefuse_WhenTheTargetFieldCannotBeResolved()
    {
        // Reachable: rules outlive their field for the soft-delete retention window. A rule whose target
        // cannot be identified cannot be validated, so it must not be editable -- treating it as
        // "no constraints apply" would let it be edited into a state the guards forbid.
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(StoredRule());
        _versions
            .GetByIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns((FieldVersion?)null);

        var result = await _update.Handle(
            new UpdateFieldVisibilityRuleCommand("enc-rule", Expr, 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
    }

    // ── Delete ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_ShouldSoftDelete_NotRemove()
    {
        // The module has no global soft-delete query filter (Oracle limitation), so every read filters
        // IsDeleted explicitly -- these flags are what those filters key on. A hard Remove would also
        // defeat the retention sweep.
        var rule = StoredRule();
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);

        var result = await _delete.Handle(
            new DeleteFieldVisibilityRuleCommand("enc-rule"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        rule.IsDeleted.Should().BeTrue();
        rule.DeletedAt.Should().NotBeNull();
        _rules.DidNotReceive().Delete(Arg.Any<FieldVisibilityRule>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_ShouldNotTouchAnotherTenantsRule()
    {
        var rule = StoredRule(tenantId: OtherTenantId);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);

        var result = await _delete.Handle(
            new DeleteFieldVisibilityRuleCommand("enc-rule"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        rule.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task Delete_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        // Same gap as Update's identical test: a platform-context caller (no TenantId) used to bypass
        // the ownership check entirely instead of being held to the same IsSuperAdmin bar every other
        // platform-row path in this module requires.
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        var rule = StoredRule(tenantId: null);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);

        var result = await _delete.Handle(
            new DeleteFieldVisibilityRuleCommand("enc-rule"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        rule.IsDeleted.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var rule = StoredRule(tenantId: null);
        _rules.GetByIdAsync(RuleId, Arg.Any<CancellationToken>()).Returns(rule);

        var result = await _delete.Handle(
            new DeleteFieldVisibilityRuleCommand("enc-rule"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        rule.IsDeleted.Should().BeTrue();
    }

    // ── Administration read ─────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Query_ShouldProjectTheOperandAndOperatorForDisplay()
    {
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        _rules
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(new List<FieldVisibilityRule> { StoredRule() });

        var result = await _query.Handle(
            new GetFieldVisibilityRulesQuery("enc-field"),
            CancellationToken.None
        );

        var row = result.Value.Single();
        row.OperandFieldKey.Should().Be("status");
        row.Operator.Should().Be("equals");
        row.IsUnreadable.Should().BeFalse();
        // The raw payload round-trips, so an editor does not have to reconstruct it lossily.
        row.ExpressionJson.Should().Be(Expr);
    }

    [Fact]
    public async Task Query_ShouldFlagAnUnreadableRule()
    {
        // Such a rule HIDES its field at runtime, so an administrator hunting a missing field has to be
        // able to see it here rather than having it listed as if it were ordinary.
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        var broken = StoredRule();
        broken.ExpressionJson = "{ not json";
        _rules
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(new List<FieldVisibilityRule> { broken });

        var result = await _query.Handle(
            new GetFieldVisibilityRulesQuery("enc-field"),
            CancellationToken.None
        );

        var row = result.Value.Single();
        row.IsUnreadable.Should().BeTrue();
        row.OperandFieldKey.Should().BeNull();
    }

    [Fact]
    public async Task Query_ShouldFlagANonContextRuleAsUnreadable()
    {
        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        PublishedVersionExists();
        var permissionRule = StoredRule();
        permissionRule.RuleType = FieldVisibilityRuleType.Permission;
        _rules
            .GetByVersionIdAsync(VersionId, Arg.Any<CancellationToken>())
            .Returns(new List<FieldVisibilityRule> { permissionRule });

        var result = await _query.Handle(
            new GetFieldVisibilityRulesQuery("enc-field"),
            CancellationToken.None
        );

        // Its expression parses perfectly well; it is flagged because this build will not EVALUATE it as
        // written, and it hides its field at runtime.
        result.Value.Single().IsUnreadable.Should().BeTrue();
    }

    [Fact]
    public async Task Query_ShouldReturnNotFoundForAnUnknownField_ButEmptyForAFieldWithNoVersion()
    {
        // Deliberately different answers. An empty list for an unknown field would say "this field has
        // no rules" about a field that does not exist; an empty list for a twin-less field is TRUE,
        // because ruling R2a means no rule can exist for it.
        _definitions
            .GetByIdAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns((CustomField?)null);
        (await _query.Handle(new GetFieldVisibilityRulesQuery("enc-field"), CancellationToken.None))
            .IsFailure.Should()
            .BeTrue();

        _definitions.GetByIdAsync(FieldId, Arg.Any<CancellationToken>()).Returns(Field());
        _versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        var empty = await _query.Handle(
            new GetFieldVisibilityRulesQuery("enc-field"),
            CancellationToken.None
        );
        empty.IsSuccess.Should().BeTrue();
        empty.Value.Should().BeEmpty();
    }
}
