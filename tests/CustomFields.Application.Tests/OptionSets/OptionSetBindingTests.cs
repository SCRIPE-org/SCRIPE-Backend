using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// Bind, rebind and unbind. The load-bearing test here is the collision refusal: a materialised option
/// takes its key verbatim from the source item, so a hand-authored option of the same name must stop
/// the whole operation rather than be quietly overwritten.
/// </summary>
public sealed class OptionSetBindingTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();
    private static readonly Guid FieldVersionId = Guid.NewGuid();
    private static readonly Guid SetVersionId = Guid.NewGuid();

    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IOptionSetRepository _sets = Substitute.For<IOptionSetRepository>();
    private readonly IOptionSetVersionRepository _setVersions =
        Substitute.For<IOptionSetVersionRepository>();
    private readonly IOptionSetItemRepository _items = Substitute.For<IOptionSetItemRepository>();
    private readonly ICustomFieldRepository _customFields =
        Substitute.For<ICustomFieldRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _uow = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public OptionSetBindingTests()
    {
        _currentUser.TenantId.Returns(TenantId);
        _enc.TryDecrypt("fv").Returns(FieldVersionId);
        _enc.TryDecrypt("sv").Returns(SetVersionId);

        // Echo the interpolation arguments back into the message, so a test can prove the refusal
        // actually NAMES the offending keys rather than merely refusing.
        _l["customFields.optionSets.localKeyCollision", Arg.Any<object>()]
            .Returns(ci =>
            {
                var args = ci.ArgAt<object>(1);
                return "collision: " + args.GetType().GetProperty("keys")!.GetValue(args);
            });
    }

    private OptionSetBindingApplier Applier() =>
        new(
            _fieldVersions,
            _fieldOptions,
            _sets,
            _setVersions,
            _items,
            _customFields,
            _enc,
            _uow,
            _currentUser,
            _l
        );

    private BindOptionSetCommandHandler Bind() => new(Applier());

    private RebindOptionSetCommandHandler Rebind() => new(Applier());

    private UnbindOptionSetCommandHandler Unbind() =>
        new(_fieldVersions, _fieldOptions, _enc, _uow, _currentUser, _l);

    private FieldVersion GivenFieldVersion(
        Guid? boundTo = null,
        Guid? tenantId = null,
        FieldVersionStatus status = FieldVersionStatus.Published
    )
    {
        var fv = new FieldVersion
        {
            Id = FieldVersionId,
            TenantId = tenantId ?? TenantId,
            FieldDefinitionId = Guid.NewGuid(),
            VersionNumber = 1,
            Status = status,
            OptionSetVersionId = boundTo,
        };
        _fieldVersions.GetByIdAsync(FieldVersionId, Arg.Any<CancellationToken>()).Returns(fv);
        return fv;
    }

    /// <summary>
    /// Stubs an open Draft sibling for <paramref name="fv"/>'s own definition -- the scenario the
    /// draft-lock guard exists for: a write to the PUBLISHED version while a draft sits open
    /// elsewhere in the same chain.
    /// </summary>
    private void GivenOpenDraftSibling(FieldVersion fv)
    {
        var draft = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = fv.TenantId,
            FieldDefinitionId = fv.FieldDefinitionId,
            VersionNumber = fv.VersionNumber + 1,
            Status = FieldVersionStatus.Draft,
        };
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(fv.FieldDefinitionId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { fv, draft });
    }

    private OptionSetVersion GivenSetVersion(
        FieldVersionStatus status = FieldVersionStatus.Published,
        Guid? tenantId = null
    )
    {
        var sv = new OptionSetVersion
        {
            Id = SetVersionId,
            TenantId = tenantId,
            OptionSetId = Guid.NewGuid(),
            VersionNumber = 1,
            Status = status,
        };
        _setVersions.GetByIdAsync(SetVersionId, Arg.Any<CancellationToken>()).Returns(sv);
        _sets
            .GetByIdAsync(sv.OptionSetId, Arg.Any<CancellationToken>())
            .Returns(
                new OptionSet
                {
                    Id = sv.OptionSetId,
                    TenantId = tenantId,
                    StableKey = "test-set",
                }
            );
        return sv;
    }

    private OptionSetItem GivenItem(string key, string label = "Label", int sortOrder = 0)
    {
        var item = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            OptionSetVersionId = SetVersionId,
            Key = key,
            LabelEn = label,
            SortOrder = sortOrder,
        };
        return item;
    }

    private void GivenItems(params OptionSetItem[] items) =>
        _items.GetByVersionIdAsync(SetVersionId, Arg.Any<CancellationToken>()).Returns(items);

    private void GivenExistingOptions(params FieldOption[] options) =>
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(options);

    private CustomField GivenDefinition(
        FieldVersion fv,
        string? options = null,
        string? optionsAr = null
    )
    {
        var definition = new CustomField
        {
            Id = fv.FieldDefinitionId,
            TenantId = fv.TenantId,
            EntityTypeKey = "party.person",
            Key = "shirt_color",
            LabelEn = "Shirt Color",
            ValueType = CustomFieldValueType.Select,
            Options = options,
            OptionsAr = optionsAr,
        };
        _customFields
            .GetByIdAsync(fv.FieldDefinitionId, Arg.Any<CancellationToken>())
            .Returns(definition);
        _customFields
            .GetByIdIgnoringTenantAsync(fv.FieldDefinitionId, Arg.Any<CancellationToken>())
            .Returns(definition);
        return definition;
    }

    private async Task AssertNothingWasWritten()
    {
        await _fieldOptions
            .DidNotReceive()
            .AddRangeAsync(Arg.Any<IEnumerable<FieldOption>>(), Arg.Any<CancellationToken>());
        _fieldOptions.DidNotReceive().UpdateRange(Arg.Any<IEnumerable<FieldOption>>());
        _fieldVersions.DidNotReceive().Update(Arg.Any<FieldVersion>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── The collision refusal ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_RefusesAndNamesTheKeys_WhenAHandAuthoredOptionWouldBeOverwritten()
    {
        // A materialised row takes its Key straight from the source item -- prefixing to carve out a
        // namespace is not available (both Key columns cap at 100 characters, so a prefix would
        // truncate long keys and manufacture the collisions it was meant to prevent). So the admin has
        // to rename their own option, and the refusal has to tell them which one.
        var fv = GivenFieldVersion();
        GivenSetVersion();
        GivenItems(GivenItem("red"), GivenItem("blue"));
        GivenExistingOptions(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = FieldVersionId,
                // Null provenance = hand-authored. This is the row that must never be silently overwritten.
                OptionSetItemId = null,
                Key = "red",
                LabelEn = "My own red",
            }
        );

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        result.Error.Message.Should().Contain("red", "the refusal has to name the offending key");
        fv.OptionSetVersionId.Should().BeNull("the binding must not be applied");
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Bind_DetectsACollision_CaseInsensitively()
    {
        // The (FieldVersionId, Key) unique index would refuse the write anyway; catching it here is
        // what turns a DbUpdateException into an answer.
        GivenFieldVersion();
        GivenSetVersion();
        GivenItems(GivenItem("RED"));
        GivenExistingOptions(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                FieldVersionId = FieldVersionId,
                OptionSetItemId = null,
                Key = "red",
                LabelEn = "My own red",
            }
        );

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
    }

    [Fact]
    public async Task Bind_DoesNotTreatASetOwnedRowAsACollision()
    {
        // Only NULL provenance is hand-authored. A row already owned by the set is the row being
        // reconciled -- treating it as a collision would make every rebind impossible.
        var fv = GivenFieldVersion();
        GivenSetVersion();
        var item = GivenItem("red", "Red");
        GivenItems(item);
        GivenExistingOptions(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                FieldVersionId = FieldVersionId,
                OptionSetItemId = item.Id,
                Key = "red",
                LabelEn = "Red",
            }
        );

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fv.OptionSetVersionId.Should().Be(SetVersionId);
    }

    // ── Happy paths ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_MaterialisesTheItems_StampedWithTheBindingFieldsTenant()
    {
        // The tenant comes from the BINDING FIELD, never from the set. A platform set bound by a
        // tenant's field materialises into that tenant's rows -- which is the whole mechanism by which
        // copying keeps tenants isolated.
        var fv = GivenFieldVersion();
        GivenSetVersion(tenantId: null);
        GivenItems(GivenItem("eg", "Egypt", 0), GivenItem("sa", "Saudi Arabia", 1));
        GivenExistingOptions();

        List<FieldOption>? inserted = null;
        await _fieldOptions.AddRangeAsync(
            Arg.Do<IEnumerable<FieldOption>>(o => inserted = o.ToList()),
            Arg.Any<CancellationToken>()
        );

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Inserted.Should().Be(2);
        inserted.Should().NotBeNull();
        inserted!.Should().OnlyContain(o => o.TenantId == TenantId);
        inserted.Select(o => o.Key).Should().Equal("eg", "sa");
        inserted.Should().OnlyContain(o => o.FieldVersionId == FieldVersionId);
        inserted.Should().OnlyContain(o => o.OptionSetItemId != null);
        fv.OptionSetVersionId.Should().Be(SetVersionId);
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bind_LeavesHandAuthoredOptionsAloneAndReportsThem()
    {
        var fv = GivenFieldVersion();
        GivenSetVersion();
        GivenItems(GivenItem("eg", "Egypt"));
        var local = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = FieldVersionId,
            OptionSetItemId = null,
            Key = "other",
            LabelEn = "Other",
            Status = FieldOptionStatus.Active,
        };
        GivenExistingOptions(local);

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PreservedLocalOptions.Should().Be(1);
        local
            .Status.Should()
            .Be(FieldOptionStatus.Active, "a hand-authored option is never touched");
        _ = fv;
    }

    [Fact]
    public async Task Rebind_UpdatesDriftedRowsInPlace_AndDeactivatesOrphanedOnes()
    {
        // Matched by provenance, not by key, so a renamed item updates in place and every stored
        // ValueOptionId pointing at that row keeps resolving. Orphans are deactivated, never deleted:
        // stored values still reference them and must stay readable.
        var previousBinding = Guid.NewGuid();
        GivenFieldVersion(boundTo: previousBinding);
        GivenSetVersion();

        var kept = GivenItem("eg", "Egypt (renamed)");
        GivenItems(kept);

        var drifted = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = FieldVersionId,
            OptionSetItemId = kept.Id,
            Key = "eg",
            LabelEn = "Egypt",
            Status = FieldOptionStatus.Active,
        };
        var orphan = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = FieldVersionId,
            OptionSetItemId = Guid.NewGuid(),
            Key = "gone",
            LabelEn = "Gone",
            Status = FieldOptionStatus.Active,
        };
        GivenExistingOptions(drifted, orphan);

        var driftedId = drifted.Id;
        var result = await Rebind()
            .Handle(new RebindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Updated.Should().Be(1);
        result.Value.Deactivated.Should().Be(1);
        drifted.LabelEn.Should().Be("Egypt (renamed)");
        drifted
            .Id.Should()
            .Be(driftedId, "the row is mutated in place so ValueOptionId keeps resolving");
        orphan.Status.Should().Be(FieldOptionStatus.Deactivated);
    }

    // ── Bound-state preconditions ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_RefusesAnAlreadyBoundFieldVersion()
    {
        // Rebinding is a separately-named command precisely because it can deactivate options a tenant
        // is already using; it must not be reachable by re-sending a bind.
        GivenFieldVersion(boundTo: Guid.NewGuid());

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Rebind_RefusesAnUnboundFieldVersion()
    {
        GivenFieldVersion(boundTo: null);

        var result = await Rebind()
            .Handle(new RebindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await AssertNothingWasWritten();
    }

    // ── Option-set-side preconditions ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldVersionStatus.Draft)]
    [InlineData(FieldVersionStatus.Deprecated)]
    [InlineData(FieldVersionStatus.Archived)]
    public async Task Bind_RefusesASetVersionThatIsNotPublished(FieldVersionStatus status)
    {
        // Draft is documented as safe to edit destructively, so a field bound to one could have its
        // materialised options' meaning changed by a later draft edit. Deprecated and Archived are
        // lists something has already moved on from.
        GivenFieldVersion();
        GivenSetVersion(status);

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Bind_RefusesASetVersionWithNoItems()
    {
        GivenFieldVersion();
        GivenSetVersion();
        GivenItems();

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await AssertNothingWasWritten();
    }

    // ── CustomField.Options sync (D18 pairing) ─────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_ShouldSyncCustomFieldOptions_WithTheMaterializedLabels()
    {
        // Ruling D18: SelectValueTypeHandler.Validate and the value-entry picker both read
        // CustomField.Options exclusively, never FieldOption. Binding writes FieldOption directly, so
        // without this sync the bound set's own labels would fail validation and never appear in the
        // picker -- the bind would be a no-op from the value-entry side.
        var fv = GivenFieldVersion();
        var definition = GivenDefinition(fv, options: "");
        GivenSetVersion();
        GivenItems(GivenItem("red", "Red", sortOrder: 0), GivenItem("blue", "Blue", sortOrder: 1));
        GivenExistingOptions();

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        definition.Options.Should().Be("Red\nBlue");
        _customFields.Received(1).Update(definition);
    }

    [Fact]
    public async Task Bind_ShouldPreserveHandAuthoredLabels_AlongsideTheMaterializedOnes()
    {
        var fv = GivenFieldVersion();
        var definition = GivenDefinition(fv, options: "Custom");
        GivenSetVersion();
        GivenItems(GivenItem("red", "Red", sortOrder: 1));
        GivenExistingOptions(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = FieldVersionId,
                OptionSetItemId = null,
                Key = "custom",
                LabelEn = "Custom",
                SortOrder = 0,
            }
        );

        await Bind().Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        definition.Options.Should().Be("Custom\nRed");
    }

    [Fact]
    public async Task Rebind_ShouldDropDeactivatedLabels_FromCustomFieldOptions()
    {
        // A label whose source item no longer exists in the target version is deactivated
        // (OptionSetMaterialiser.Plan), not deleted -- and must not still count as a valid value.
        var fv = GivenFieldVersion(boundTo: SetVersionId);
        var definition = GivenDefinition(fv, options: "Red\nGreen");
        GivenSetVersion();
        GivenItems(GivenItem("red", "Red", sortOrder: 0));
        var greenSourceItemId = Guid.NewGuid();
        GivenExistingOptions(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldVersionId = FieldVersionId,
                OptionSetItemId = greenSourceItemId,
                Key = "green",
                LabelEn = "Green",
                SortOrder = 1,
            }
        );

        var result = await Rebind()
            .Handle(new RebindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        definition.Options.Should().Be("Red");
    }

    // ── Draft lock ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_Refuses_WhenBindingThePublishedVersionWhileADraftSiblingIsOpen()
    {
        // Binding the PUBLISHED version writes live immediately; that write would be silently
        // discarded the moment the open draft published and demoted this version to Deprecated.
        var fv = GivenFieldVersion();
        GivenOpenDraftSibling(fv);
        GivenSetVersion();
        GivenItems(GivenItem("red"));

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Bind_AllowsBindingADraftVersionDirectly_EvenWithAPublishedSiblingInTheSameChain()
    {
        // The documented SAFE path (OptionSetBindingApplier's own header): binding a DRAFT field
        // version changes nothing live until that draft is published. The lock only narrows to the
        // PUBLISHED write, never to this one.
        var fv = GivenFieldVersion(status: FieldVersionStatus.Draft);
        GivenSetVersion();
        GivenItems(GivenItem("red"));

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _fieldVersions.Received(1).Update(fv);
    }

    [Fact]
    public async Task Unbind_Refuses_WhenUnbindingThePublishedVersionWhileADraftSiblingIsOpen()
    {
        var fv = GivenFieldVersion(boundTo: SetVersionId);
        GivenOpenDraftSibling(fv);

        var result = await Unbind()
            .Handle(new UnbindOptionSetCommand("fv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        _fieldVersions.DidNotReceive().Update(Arg.Any<FieldVersion>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Tenant isolation ────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bind_RefusesAnotherTenantsFieldVersion()
    {
        // Everything else on this path is deliberately made VALID -- a published set version with a
        // real item, and no local options to collide with -- so the ownership guard is the only thing
        // that can refuse. An earlier version of this test stubbed only the field version, which left
        // the set version null; the bind then returned NotFound for the missing set instead, and
        // deleting the ownership guard entirely still produced a passing test. Mutation M22 caught
        // exactly that.
        var fv = GivenFieldVersion(tenantId: OtherTenantId);
        GivenSetVersion();
        GivenItems(GivenItem("eg", "Egypt"));
        GivenExistingOptions();

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        fv.OptionSetVersionId.Should().BeNull("the binding must not be applied");
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Bind_RefusesAnotherTenantsSetVersion()
    {
        GivenFieldVersion();
        GivenSetVersion(tenantId: OtherTenantId);

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await AssertNothingWasWritten();
    }

    [Fact]
    public async Task Bind_AllowsAPlatformOwnedSetVersion()
    {
        // The control case for the guard above: a platform set version (TenantId null) is bindable by
        // every tenant -- that is what a shared platform set IS.
        GivenFieldVersion();
        GivenSetVersion(tenantId: null);
        GivenItems(GivenItem("eg", "Egypt"));
        GivenExistingOptions();

        var result = await Bind()
            .Handle(new BindOptionSetCommand("fv", "sv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    // ── Unbind ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Unbind_ClearsTheBindingAndWritesNoOptionRows()
    {
        // Deactivating the set-owned rows would silently empty the field's picker while every stored
        // value stays valid; adopting them would make a later rebind collide with itself on every key.
        // Leaving them is the only behaviour that neither loses data nor blocks a rebind.
        var fv = GivenFieldVersion(boundTo: SetVersionId);
        var setOwned = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = FieldVersionId,
            OptionSetItemId = Guid.NewGuid(),
            Key = "eg",
            LabelEn = "Egypt",
            Status = FieldOptionStatus.Active,
        };
        var local = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = FieldVersionId,
            OptionSetItemId = null,
            Key = "other",
            LabelEn = "Other",
            Status = FieldOptionStatus.Active,
        };
        GivenExistingOptions(setOwned, local);

        var result = await Unbind()
            .Handle(new UnbindOptionSetCommand("fv"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fv.OptionSetVersionId.Should().BeNull();
        setOwned.Status.Should().Be(FieldOptionStatus.Active);
        setOwned
            .OptionSetItemId.Should()
            .NotBeNull("provenance records where the row came from, which stays true");
        local.Status.Should().Be(FieldOptionStatus.Active);
        result.Value.Untouched.Should().Be(1);
        result.Value.PreservedLocalOptions.Should().Be(1);
        _fieldOptions.DidNotReceive().UpdateRange(Arg.Any<IEnumerable<FieldOption>>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unbind_RefusesAnUnboundFieldVersion()
    {
        GivenFieldVersion(boundTo: null);

        var result = await Unbind()
            .Handle(new UnbindOptionSetCommand("fv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unbind_RefusesAnotherTenantsFieldVersion()
    {
        GivenFieldVersion(boundTo: SetVersionId, tenantId: OtherTenantId);

        var result = await Unbind()
            .Handle(new UnbindOptionSetCommand("fv"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
