using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.TypeChange;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using FluentAssertions;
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
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task BeginTransactionAsync(System.Data.IsolationLevel level, CancellationToken ct = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> op, CancellationToken ct = default) => op(ct);
        public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> op, CancellationToken ct = default) => op(ct);
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private ChangeFieldTypeCommandHandler Handler() => new(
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
        Substitute.For<ILocalizer>());

    private RollbackFieldTypeChangeCommandHandler Rollback() => new(
        new FieldValueSnapshotRepository(_db),
        new EntityFieldValueRepository(_db),
        new CustomFieldRepository(_db),
        new FieldDefinitionRepository(_db),
        new FieldVersionRepository(_db),
        new RealUnitOfWork(_db),
        _currentUser,
        NullLogger<RollbackFieldTypeChangeCommandHandler>.Instance);

    private void SeedField(CustomFieldValueType type)
    {
        _db.CustomFields.Add(new CustomField
        {
            Id = _fieldId,
            TenantId = TenantId,
            EntityTypeKey = "party.person",
            Key = "note",
            LabelEn = "Note",
            ValueType = type,
        });

        _db.FieldDefinitions.Add(new FieldDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "party.person",
            StableKey = "note",
            LabelEn = "Note",
        });

        _db.SaveChanges();
    }

    private EntityFieldValue SeedValue(Action<EntityFieldValue> populate)
    {
        var value = new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityTypeKey = "party.person",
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

        var result = await Handler().Handle(
            Change(CustomFieldValueType.Duration, confirm: true), default);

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
        result.Value.JobRunId.Should().NotBe(Guid.Empty, "an applied change must be rollbackable");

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
        (await _db.CustomFields.FindAsync(_fieldId))!.ValueType
            .Should().Be(CustomFieldValueType.LongText);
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

        var result = await Handler().Handle(
            Change(CustomFieldValueType.Number, confirm: true), default);

        result.IsSuccess.Should().BeTrue("a refusal is a reported outcome, not an error");
        result.Value!.Applied.Should().BeFalse();
        result.Value.TotalRefusals.Should().Be(1);
        result.Value.Refusals.Should().ContainSingle()
            .Which.OwnerEntityId.Should().Be(bad.OwnerEntityId);
        result.Value.JobRunId.Should().Be(Guid.Empty, "nothing happened, so nothing can be undone");

        // Nothing moved, including the row that WOULD have converted.
        (await _db.EntityFieldValues.FindAsync(good.Id))!.ValueText.Should().Be("42");
        (await _db.EntityFieldValues.FindAsync(good.Id))!.ValueNumber.Should().BeNull();
        (await _db.EntityFieldValues.FindAsync(bad.Id))!.ValueText.Should().Be("not a number");
        (await _db.CustomFields.FindAsync(_fieldId))!.ValueType
            .Should().Be(CustomFieldValueType.Text, "the declared type must not move either");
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

        var snapshots = await _db.FieldValueSnapshots
            .IgnoreQueryFilters()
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
        reloadedA.ValueLongText.Should().BeNull("the converted column must be cleared again");
        reloadedB!.ValueText.Should().Be("world");
        reloadedB.ValueLongText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_moves_the_declared_type_back()
    {
        SeedField(CustomFieldValueType.Text);
        SeedValue(v => v.ValueText = "hello");

        var change = await Handler().Handle(Change(CustomFieldValueType.LongText), default);
        await Rollback().Handle(new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        (await _db.CustomFields.FindAsync(_fieldId))!.ValueType
            .Should().Be(CustomFieldValueType.Text,
                "restored values sitting in a column the field no longer claims would be invisible");
    }

    [Fact]
    public async Task Rollback_of_an_unknown_run_is_refused()
    {
        var undo = await Rollback().Handle(
            new RollbackFieldTypeChangeCommand(Guid.NewGuid()), default);

        undo.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Rollback_of_an_empty_run_id_is_refused_rather_than_matching_nothing()
    {
        // Guid.Empty is what a refused change returns as its JobRunId. Querying for it would match no
        // rows and report a successful no-op rollback, which is a lie.
        var undo = await Rollback().Handle(
            new RollbackFieldTypeChangeCommand(Guid.Empty), default);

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

        var undo = await Rollback().Handle(
            new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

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

        var undo = await Rollback().Handle(
            new RollbackFieldTypeChangeCommand(change.Value!.JobRunId), default);

        undo.IsSuccess.Should().BeFalse();
    }

    // ── MultiSelect children ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_multiselect_with_several_selections_refuses_conversion_to_Select()
    {
        SeedField(CustomFieldValueType.MultiSelect);
        var value = SeedValue(_ => { });

        _db.EntityFieldValueOptions.AddRange(
            new EntityFieldValueOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityFieldValueId = value.Id,
                FieldOptionId = Guid.NewGuid(),
                OptionLabelSnapshot = "Red",
            },
            new EntityFieldValueOption
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityFieldValueId = value.Id,
                FieldOptionId = Guid.NewGuid(),
                OptionLabelSnapshot = "Blue",
            });
        await _db.SaveChangesAsync();

        var result = await Handler().Handle(
            Change(CustomFieldValueType.Select, confirm: true), default);

        result.Value!.Applied.Should().BeFalse();
        result.Value.TotalRefusals.Should().Be(1);
        result.Value.Refusals[0].Reason.Should().Contain("2");
    }

    [Fact]
    public async Task A_multiselect_with_one_selection_converts_and_the_selection_is_snapshotted()
    {
        SeedField(CustomFieldValueType.MultiSelect);
        var value = SeedValue(_ => { });
        var optionId = Guid.NewGuid();

        _db.EntityFieldValueOptions.Add(new EntityFieldValueOption
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            EntityFieldValueId = value.Id,
            FieldOptionId = optionId,
            OptionLabelSnapshot = "Red",
        });
        await _db.SaveChangesAsync();

        var result = await Handler().Handle(
            Change(CustomFieldValueType.Select, confirm: true), default);

        result.Value!.Applied.Should().BeTrue();
        (await _db.EntityFieldValues.FindAsync(value.Id))!.ValueOptionId.Should().Be(optionId);

        // The selection has to be in the snapshot, or a rollback would restore a MultiSelect that had
        // lost every choice.
        var snapshot = await _db.FieldValueSnapshots.IgnoreQueryFilters().FirstAsync();
        FieldValuePriorState.Deserialize(snapshot.PriorStateJson)!
            .SelectedOptionIds.Should().Equal([optionId]);
    }
}
