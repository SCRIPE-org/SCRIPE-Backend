using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.TypeChange;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace CustomFields.Application.Tests.TypeChange;

/// <summary>
/// Wave 6 row 6.2's exit gate, clause by clause: a field's type can be changed, on a table with real
/// data, with a rollback, that restores the prior state exactly.
///
/// <para>
/// Driven against a real <c>CustomFieldsDbContext</c> with real repositories and a unit of work that
/// genuinely saves, so every assertion is made by re-reading the database rather than by inspecting
/// objects the handler happened to leave in memory. A substituted unit of work would let a handler that
/// never persisted anything pass every test here.
/// </para>
/// </summary>
public class ChangeFieldTypeCommandHandlerTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private const string EncryptedFieldId = "encrypted-field-id";

    private readonly CustomFieldsDbContext _db =
        TestSupport.CustomFieldsTestDbContextFactory.Create(TenantId);

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    private readonly Guid _fieldId = Guid.NewGuid();
    private readonly Guid _versionId = Guid.NewGuid();

    public ChangeFieldTypeCommandHandlerTests()
    {
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _enc.TryDecrypt(EncryptedFieldId).Returns(_fieldId);
        _clock.UtcNow.Returns(new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>A unit of work that really commits, so persistence is part of what is asserted.</summary>
    private sealed class RealUnitOfWork(CustomFieldsDbContext db) : ICustomFieldsUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
            db.SaveChangesAsync(ct);

        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task BeginTransactionAsync(
            System.Data.IsolationLevel level,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> op,
            CancellationToken ct = default
        ) => op(ct);

        public Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> op,
            CancellationToken ct = default
        ) => op(ct);

        public void Dispose() { }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public bool IsUniqueConstraintViolation(Exception exception) =>
            new CustomFields.Infrastructure.Persistence.CustomFieldsUnitOfWork(
                db
            ).IsUniqueConstraintViolation(exception);

        public bool IsConcurrencyConflict(Exception exception) =>
            new CustomFields.Infrastructure.Persistence.CustomFieldsUnitOfWork(
                db
            ).IsConcurrencyConflict(exception);
    }

    private ChangeFieldTypeCommandHandler Handler() =>
        new(
            new CustomFieldRepository(_db),
            new FieldDefinitionRepository(_db),
            new FieldVersionRepository(_db),
            new EntityFieldValueRepository(_db),
            new EntityFieldValueOptionRepository(_db),
            new FieldValueSnapshotRepository(_db),
            new RealUnitOfWork(_db),
            _enc,
            _currentUser,
            _clock,
            NullLogger<ChangeFieldTypeCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );

    private RollbackFieldTypeChangeCommandHandler Rollback() =>
        new(
            new FieldValueSnapshotRepository(_db),
            new EntityFieldValueRepository(_db),
            new CustomFieldRepository(_db),
            new FieldDefinitionRepository(_db),
            new FieldVersionRepository(_db),
            new RealUnitOfWork(_db),
            _currentUser,
            NullLogger<RollbackFieldTypeChangeCommandHandler>.Instance,
            clock: _clock
        );

    private void SeedField(CustomFieldValueType type)
    {
        _db.CustomFields.Add(
            new CustomField
            {
                Id = _fieldId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                Key = "note",
                LabelEn = "Note",
                ValueType = type,
            }
        );

        _db.FieldDefinitions.Add(
            new FieldDefinition
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                StableKey = "note",
                LabelEn = "Note",
            }
        );

        _db.SaveChanges();
    }

    /// <summary>
    /// Seeds a value owned by an arbitrary tenant -- normally one the test DbContext's ambient filter
    /// does NOT match, which is the only way to exercise a cross-tenant read from a test.
    /// </summary>
    private EntityFieldValue SeedValueForTenant(Guid tenantId, Action<EntityFieldValue> populate)
    {
        var value = new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = _fieldId,
            FieldVersionId = _versionId,
        };
        populate(value);
        _db.EntityFieldValues.Add(value);
        _db.SaveChanges();
        return value;
    }

    private EntityFieldValue SeedValue(Action<EntityFieldValue> populate)
    {
        var value = new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "contacts.person",
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = _fieldId,
            FieldVersionId = _versionId,
        };
        populate(value);
        _db.EntityFieldValues.Add(value);
        _db.SaveChanges();
        return value;
    }

    private ChangeFieldTypeCommand Change(CustomFieldValueType to, bool confirm = false) =>
        new(EncryptedFieldId, to, confirm);

    // ── Authority and classification gates ───────────────────────────────────────────────────

    [Fact]
    public async Task A_non_super_admin_is_refused()
    {
        _currentUser.IsSuperAdmin.Returns(false);
        SeedField(CustomFieldValueType.Text);

        var result = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task An_impossible_conversion_is_refused_even_with_confirmation()
    {
        // There is no force flag for an impossible conversion, and confirming does not create one.
        SeedField(CustomFieldValueType.Color);

        var result = await Handler()
            .Handle(Change(CustomFieldValueType.Duration, confirm: true), default);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Changing_a_field_to_its_current_type_is_refused()
    {
        SeedField(CustomFieldValueType.Text);

        var result = await Handler().Handle(Change(CustomFieldValueType.Text), default);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task A_lossy_conversion_without_confirmation_is_refused_and_writes_nothing()
    {
        SeedField(CustomFieldValueType.Text);
        var value = SeedValue(v => v.ValueText = "42");

        var result = await Handler().Handle(Change(CustomFieldValueType.Number), default);

        result.IsSuccess.Should().BeFalse();
        (await _db.EntityFieldValues.FindAsync(value.Id))!.ValueText.Should().Be("42");
        _db.FieldValueSnapshots.Should().BeEmpty("a refused command must not capture snapshots");
    }

    // ── Clause 1 and 2: the type changes, on a table with real data ──────────────────────────

    [Fact]
    public async Task A_clean_conversion_applies_and_moves_every_value()
    {
        SeedField(CustomFieldValueType.Text);
        var a = SeedValue(v => v.ValueText = "hello");
        var b = SeedValue(v => v.ValueText = "world");

        var result = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Applied.Should().BeTrue();
        result.Value.Converted.Should().Be(2);
        result.Value.JobRunId.Should().NotBe(Guid.Empty);

        var reloadedA = await _db.EntityFieldValues.FindAsync(a.Id);
        var reloadedB = await _db.EntityFieldValues.FindAsync(b.Id);
        reloadedA!.ValueLongText.Should().Be("hello");
        reloadedA.ValueText.Should().BeNull();
        reloadedB!.ValueLongText.Should().Be("world");

        var field = await _db.CustomFields.FindAsync(_fieldId);
        field!.ValueType.Should().Be(CustomFieldValueType.LongText);
    }

    [Fact]
    public async Task A_field_with_no_values_converts_successfully()
    {
        // Applied is true and Converted is zero. Distinguishing these is why Applied exists.
        SeedField(CustomFieldValueType.Text);

        var result = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        result.Value!.Applied.Should().BeTrue();
        result.Value.Converted.Should().Be(0);
        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(CustomFieldValueType.LongText);
    }

    // ── The dry run is the safety property ───────────────────────────────────────────────────

    [Fact]
    public async Task One_unconvertible_value_refuses_the_whole_change_and_writes_nothing()
    {
        // THE most important test in this file. A partial conversion would leave the good rows in
        // ValueNumber and the bad row in ValueText while the field declares Number, so that record
        // reads as empty while its data is still on disk.
        SeedField(CustomFieldValueType.Text);
        var good = SeedValue(v => v.ValueText = "42");
        var bad = SeedValue(v => v.ValueText = "not a number");

        var result = await Handler()
            .Handle(Change(CustomFieldValueType.Number, confirm: true), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Applied.Should().BeFalse();
        result.Value.TotalRefusals.Should().Be(1);
        result
            .Value.Refusals.Should()
            .ContainSingle()
            .Which.OwnerEntityId.Should()
            .Be(bad.OwnerEntityId);
        result.Value.JobRunId.Should().Be(Guid.Empty, "nothing happened, so nothing can be undone");

        // Nothing moved, including the row that WOULD have converted.
        (await _db.EntityFieldValues.FindAsync(good.Id))!.ValueText.Should().Be("42");
        (await _db.EntityFieldValues.FindAsync(good.Id))!.ValueNumber.Should().BeNull();
        (await _db.EntityFieldValues.FindAsync(bad.Id))!.ValueText.Should().Be("not a number");
        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(CustomFieldValueType.Text, "the declared type must not move either");
        _db.FieldValueSnapshots.Should().BeEmpty();
    }

    [Fact]
    public async Task The_dry_run_does_not_dirty_the_change_tracker()
    {
        // A dry run that mutated tracked entities would have its "probe" conversions persisted by the
        // next SaveChanges anywhere in the request. It converts detached clones for this reason.
        SeedField(CustomFieldValueType.Text);
        var value = SeedValue(v => v.ValueText = "not a number");

        await Handler().Handle(Change(CustomFieldValueType.Number, confirm: true), default);
        await _db.SaveChangesAsync();

        (await _db.EntityFieldValues.FindAsync(value.Id))!.ValueText.Should().Be("not a number");
    }

    // ── Clause 3 and 4: rollback, restoring the prior state exactly ──────────────────────────

    [Fact]
    public async Task A_snapshot_is_captured_for_every_converted_value()
    {
        SeedField(CustomFieldValueType.Text);
        SeedValue(v => v.ValueText = "hello");
        SeedValue(v => v.ValueText = "world");

        var result = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        var snapshots = await _db
            .FieldValueSnapshots.IgnoreQueryFilters()
            .Where(s => s.JobRunId == result.Value!.JobRunId)
            .ToListAsync();

        snapshots.Should().HaveCount(2);
        snapshots.Should().OnlyContain(s => s.ExpiresAtUtc > s.CapturedAtUtc);
    }

    [Fact]
    public async Task A_snapshot_holds_the_state_from_BEFORE_the_conversion()
    {
        // Capturing after converting would store the converted state and make rollback a no-op that
        // reported success -- the worst available failure, because it looks like it worked.
        SeedField(CustomFieldValueType.Text);
        SeedValue(v => v.ValueText = "hello");

        var result = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        var snapshot = await _db.FieldValueSnapshots.IgnoreQueryFilters().FirstAsync();
        var prior = FieldValuePriorState.Deserialize(snapshot.PriorStateJson);

        prior!.ValueText.Should().Be("hello");
        prior.ValueLongText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_restores_every_value_exactly()
    {
        SeedField(CustomFieldValueType.Text);
        var a = SeedValue(v => v.ValueText = "hello");
        var b = SeedValue(v => v.ValueText = "world");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);
        var runId = change.Value!.JobRunId;

        var undo = await Rollback().Handle(new RollbackFieldTypeChangeCommand(runId), default);

        undo.IsSuccess.Should().BeTrue();
        undo.Value!.Restored.Should().Be(2);
        undo.Value.ValuesGone.Should().Be(0);
        undo.Value.Unreadable.Should().Be(0);

        var reloadedA = await _db.EntityFieldValues.FindAsync(a.Id);
        var reloadedB = await _db.EntityFieldValues.FindAsync(b.Id);
        reloadedA!.ValueText.Should().Be("hello");
        reloadedA.ValueLongText.Should().BeNull();
        reloadedB!.ValueText.Should().Be("world");
        reloadedB.ValueLongText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_restores_values_belonging_to_a_DIFFERENT_tenant_than_the_caller()
    {
        // THE ASYMMETRY THIS PINS. The forward conversion reads by definition id across every tenant
        // (GetPageByDefinitionIgnoringTenantAsync), because a platform-owned field is inherited by all
        // of them. The rollback therefore has to read the same way. It did not: it used the base
        // FindAsync -- DbSet.Where(!IsDeleted).Where(predicate), no IgnoreQueryFilters -- under a
        // comment that claimed the read was already cross-tenant. Every value outside the ambient
        // tenant came back null, was counted as "value gone", and the declared type was reverted
        // anyway, leaving those rows in a column the field no longer claims: unreachable data, on the
        // recovery path an operator runs precisely when something has already gone wrong.
        //
        // Every other rollback test seeds values under the SAME tenant the test DbContext filters on,
        // which is exactly why the suite stayed green through it.
        SeedField(CustomFieldValueType.Text);
        var mine = SeedValue(v => v.ValueText = "mine");
        var theirs = SeedValueForTenant(Guid.NewGuid(), v => v.ValueText = "theirs");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);
        change.IsSuccess.Should().BeTrue();
        change.Value!.Examined.Should().Be(2, "the forward job reads across tenants");

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value.JobRunId), default);

        undo.IsSuccess.Should().BeTrue();
        undo.Value!.SnapshotsFound.Should().Be(2);
        undo.Value.Restored.Should()
            .Be(2, "both tenants' rows were converted, so both must come back");
        undo.Value.ValuesGone.Should()
            .Be(0, "neither row was deleted -- they were merely filtered out");
        undo.Value.TypeReverted.Should().BeTrue();

        var reloadedMine = await _db
            .EntityFieldValues.IgnoreQueryFilters()
            .FirstAsync(v => v.Id == mine.Id);
        var reloadedTheirs = await _db
            .EntityFieldValues.IgnoreQueryFilters()
            .FirstAsync(v => v.Id == theirs.Id);

        reloadedMine.ValueText.Should().Be("mine");
        reloadedMine.ValueLongText.Should().BeNull();
        reloadedTheirs.ValueText.Should().Be("theirs");
        reloadedTheirs.ValueLongText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_refuses_to_revert_the_declared_type_when_it_restored_nothing()
    {
        // The other half of the same guard. If no value could be put back, flipping the declared type
        // manufactures the exact mixed state the rollback exists to undo. Better to leave the field
        // describing its data honestly and report TypeReverted: false.
        SeedField(CustomFieldValueType.Text);
        var only = SeedValue(v => v.ValueText = "hello");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        // Hard-delete the row so the rollback genuinely cannot restore it -- "values gone" rather
        // than "values filtered out", which is the case the branch above already covers.
        _db.EntityFieldValues.Remove(
            await _db.EntityFieldValues.IgnoreQueryFilters().FirstAsync(v => v.Id == only.Id)
        );
        await _db.SaveChangesAsync();

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        undo.IsSuccess.Should().BeTrue();
        undo.Value!.Restored.Should().Be(0);
        undo.Value.ValuesGone.Should().Be(1);
        undo.Value.TypeReverted.Should().BeFalse();

        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(
                CustomFieldValueType.LongText,
                "reverting the declared type with no data behind it would strand the field"
            );
    }

    [Fact]
    public async Task Rollback_moves_the_declared_type_back()
    {
        SeedField(CustomFieldValueType.Text);
        SeedValue(v => v.ValueText = "hello");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);
        await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(
                CustomFieldValueType.Text,
                "restored values sitting in a column the field no longer claims would be invisible"
            );
    }

    // ── The declared type, not just the column family, must come back ───────────────────────

    [Fact]
    public async Task Rollback_restores_the_declared_type_exactly_for_Percent_to_Number()
    {
        // Percent and Number share ValueNumber. A rollback that inferred the type from the column
        // alone could only ever land on Number -- this proves it lands on the type the field
        // actually had, because that is what FieldValuePriorState.Capture recorded before the change.
        SeedField(CustomFieldValueType.Percent);
        SeedValue(v => v.ValueNumber = 42m);

        var change = await Handler().Handle(Change(CustomFieldValueType.Number), default);
        change.Value!.Applied.Should().BeTrue();

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value.JobRunId), default);

        undo.Value!.TypeReverted.Should().BeTrue();
        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(CustomFieldValueType.Percent);
    }

    [Fact]
    public async Task Rollback_restores_the_declared_type_exactly_for_Rating_to_Number()
    {
        // Same proof as the Percent case, for the other member of the ValueNumber family.
        SeedField(CustomFieldValueType.Rating);
        SeedValue(v => v.ValueNumber = 3m);

        var change = await Handler().Handle(Change(CustomFieldValueType.Number), default);
        change.Value!.Applied.Should().BeTrue();

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value.JobRunId), default);

        undo.Value!.TypeReverted.Should().BeTrue();
        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(CustomFieldValueType.Rating);
    }

    [Fact]
    public async Task Rollback_falls_back_to_column_family_inference_when_the_prior_type_was_never_recorded()
    {
        // Simulates a snapshot written by a build that predates FieldValuePriorState.PriorValueType:
        // the JSON simply has no such property, exactly like an old row in a real database. The
        // rollback must still succeed rather than hard-fail on a legacy snapshot.
        SeedField(CustomFieldValueType.LongText);
        var value = SeedValue(v => v.ValueLongText = "hello");

        var runId = Guid.NewGuid();
        var legacyJson = $"{{\"FieldVersionId\":\"{_versionId}\",\"ValueText\":\"hello\"}}";
        _db.FieldValueSnapshots.Add(
            new FieldValueSnapshot
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                JobRunId = runId,
                EntityFieldValueId = value.Id,
                FieldDefinitionId = _fieldId,
                PriorStateJson = legacyJson,
                CapturedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7),
            }
        );
        await _db.SaveChangesAsync();

        var undo = await Rollback().Handle(new RollbackFieldTypeChangeCommand(runId), default);

        undo.Value!.TypeReverted.Should()
            .BeTrue(
                "a legacy snapshot with no recorded prior type must still fall back to column-family "
                    + "inference, not fail outright"
            );
        (await _db.CustomFields.FindAsync(_fieldId))!
            .ValueType.Should()
            .Be(
                CustomFieldValueType.Text,
                "ValueText is the only evidence a legacy snapshot carries of its own type"
            );
    }

    [Fact]
    public async Task Rollback_of_an_unknown_run_is_refused()
    {
        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(Guid.NewGuid()), default);

        undo.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Rollback_of_an_empty_run_id_is_refused_rather_than_matching_nothing()
    {
        // Guid.Empty is what a refused change returns as its JobRunId. Querying for it would match no
        // rows and report a successful no-op rollback, which is a lie.
        var undo = await Rollback().Handle(new RollbackFieldTypeChangeCommand(Guid.Empty), default);

        undo.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Rollback_reports_a_value_that_no_longer_exists_instead_of_claiming_success()
    {
        SeedField(CustomFieldValueType.Text);
        var value = SeedValue(v => v.ValueText = "hello");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        // Hard-remove the row, simulating a record deleted between the change and the rollback.
        _db.EntityFieldValues.Remove(await _db.EntityFieldValues.FindAsync(value.Id) ?? value);
        await _db.SaveChangesAsync();

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        undo.Value!.ValuesGone.Should().Be(1);
        undo.Value.Restored.Should().Be(0);
    }

    [Fact]
    public async Task A_non_super_admin_cannot_roll_back()
    {
        SeedField(CustomFieldValueType.Text);
        SeedValue(v => v.ValueText = "hello");
        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);

        _currentUser.IsSuperAdmin.Returns(false);

        var undo = await Rollback()
            .Handle(new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        undo.IsSuccess.Should().BeFalse();
    }

    // ── MultiSelect is no longer convertible, and the handler must say so ───────────────────

    [Fact]
    public async Task A_multiselect_cannot_be_converted_to_Select_at_all_any_more()
    {
        // Both directions were withdrawn after review: the conversion could not create or delete the
        // EntityFieldValueOption child rows, and the rollback could not restore them. The handler must
        // refuse before touching anything, rather than converting the parent and orphaning children.
        SeedField(CustomFieldValueType.MultiSelect);
        var value = SeedValue(_ => { });

        _db.EntityFieldValueOptions.Add(
            new EntityFieldValueOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityFieldValueId = value.Id,
                FieldOptionId = Guid.NewGuid(),
                OptionLabelSnapshot = "Red",
            }
        );
        await _db.SaveChangesAsync();

        var result = await Handler()
            .Handle(Change(CustomFieldValueType.Select, confirm: true), default);

        result.IsSuccess.Should().BeFalse();
        _db.FieldValueSnapshots.Should().BeEmpty();
        (await _db.EntityFieldValues.FindAsync(value.Id))!.ValueOptionId.Should().BeNull();
    }
}
