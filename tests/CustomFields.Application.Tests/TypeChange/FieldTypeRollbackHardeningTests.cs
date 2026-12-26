using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Application.TypeChange;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.TypeChange;

/// <summary>
/// Regression tests verifying snapshot expiration enforcement, single active conversion-run
/// ownership (even across zero-row follow-up conversions), and atomic post-conversion
/// reconciliation during <see cref="RollbackFieldTypeChangeCommandHandler"/>.
/// </summary>
public sealed class FieldTypeRollbackHardeningTests : IDisposable
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000099");
    private const string EncFieldId = "enc-rollback-hardening-field";

    private readonly CustomFieldsDbContext _db = CustomFieldsTestDbContextFactory.Create(TenantId);
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly Guid _fieldId = Guid.NewGuid();
    private DateTime _now = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    public FieldTypeRollbackHardeningTests()
    {
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _enc.TryDecrypt(EncFieldId).Returns(_fieldId);
        _clock.UtcNow.Returns(_ => _now);
    }

    public void Dispose() => _db.Dispose();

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
            new CustomFieldsUnitOfWork(db).IsUniqueConstraintViolation(exception);

        public bool IsConcurrencyConflict(Exception exception) =>
            new CustomFieldsUnitOfWork(db).IsConcurrencyConflict(exception);
    }

    private ChangeFieldTypeCommandHandler ChangeHandler() =>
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

    private RollbackFieldTypeChangeCommandHandler RollbackHandler() =>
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

    private Guid SeedField(CustomFieldValueType type)
    {
        var versionId = Guid.NewGuid();
        _db.CustomFields.Add(
            new CustomField
            {
                Id = _fieldId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                Key = "metric",
                LabelEn = "Metric",
                ValueType = type,
            }
        );
        _db.FieldDefinitions.Add(
            new FieldDefinition
            {
                Id = _fieldId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                StableKey = "metric",
                LabelEn = "Metric",
                Status = FieldDefinitionStatus.Published,
            }
        );
        _db.FieldVersions.Add(
            new FieldVersion
            {
                Id = versionId,
                TenantId = TenantId,
                FieldDefinitionId = _fieldId,
                VersionNumber = 1,
                ValueType = type,
                Status = FieldVersionStatus.Published,
            }
        );
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return versionId;
    }

    [Fact]
    public async Task Rollback_RefusesExpiredSnapshots_WithNotFound()
    {
        var verId = SeedField(CustomFieldValueType.Number);
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 10m,
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var change = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.Text, false),
                CancellationToken.None
            );
        change.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        // Advance clock past the 7-day retention window even if background purge has not yet run.
        _now = _now.AddDays(7).AddSeconds(1);

        var rollback = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );

        rollback.IsSuccess.Should().BeFalse();
        rollback.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Rollback_RefusesOlderRun_AfterSecondConversionSupersedesIt_IncludingZeroValueRun()
    {
        var verId = SeedField(CustomFieldValueType.Number);
        var valId = Guid.NewGuid();
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = valId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 10m,
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var run1 = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.Text, false),
                CancellationToken.None
            );
        run1.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        // Hard-remove the value row before a second type change so run 2 creates zero snapshots
        // of its own (total == 0) while still changing the field to LongText.
        _db.EntityFieldValues.Remove(await _db.EntityFieldValues.SingleAsync(v => v.Id == valId));
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        _now = _now.AddMinutes(5);
        var run2 = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.LongText, false),
                CancellationToken.None
            );
        run2.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        var undoRun1 = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(run1.Value.JobRunId),
                CancellationToken.None
            );

        undoRun1.IsSuccess.Should().BeFalse();
        var field = await _db.CustomFields.SingleAsync(f => f.Id == _fieldId);
        field.ValueType.Should().Be(CustomFieldValueType.LongText);
    }

    [Fact]
    public async Task Rollback_ConvertsConvertiblePostConversionRows_AndRefusesAtomicallyWhenAnyFails()
    {
        var verId = SeedField(CustomFieldValueType.Number);
        var snapshotRowId = Guid.NewGuid();
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = snapshotRowId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 12m,
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var change = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.Text, false),
                CancellationToken.None
            );
        change.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        // Add a post-conversion row whose Text is invalid as a Number.
        var badPostId = Guid.NewGuid();
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = badPostId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueText = "not-a-number",
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        // Must refuse atomically and mutate NEITHER the snapshotted row NOR the field type.
        var rejected = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );
        rejected.IsSuccess.Should().BeFalse();
        rejected.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        (await _db.CustomFields.SingleAsync(f => f.Id == _fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Text);
        var snapshotRowStillText = await _db.EntityFieldValues.SingleAsync(v =>
            v.Id == snapshotRowId
        );
        snapshotRowStillText.ValueText.Should().Be("12");
        snapshotRowStillText.ValueNumber.Should().BeNull();
        _db.ChangeTracker.Clear();

        // Replace post-conversion text with a valid decimal; rollback now converts both rows and
        // reverts the declared type cleanly.
        var badPostRow = await _db.EntityFieldValues.SingleAsync(v => v.Id == badPostId);
        badPostRow.ValueText = "99.5";
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var ok = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );

        ok.IsSuccess.Should().BeTrue();
        ok.Value.Restored.Should().Be(1);
        ok.Value.TypeReverted.Should().BeTrue();
        (await _db.CustomFields.SingleAsync(f => f.Id == _fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Number);
        var reconciledPost = await _db.EntityFieldValues.SingleAsync(v => v.Id == badPostId);
        reconciledPost.ValueNumber.Should().Be(99.5m);
        reconciledPost.ValueText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_RefusesPostConversionNumberExceedingNumeric18Scale6_WithoutMutating()
    {
        var verId = SeedField(CustomFieldValueType.Number);
        var snapshotRowId = Guid.NewGuid();
        var postRowId = Guid.NewGuid();
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = snapshotRowId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 1.5m,
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var change = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.LongText, false),
                CancellationToken.None
            );
        change.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        // Seven decimal places would silently round on PostgreSQL numeric(18,6).
        _db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = postRowId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueLongText = "0.1234567",
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var refused = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );
        refused.IsSuccess.Should().BeFalse();
        refused.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        (await _db.CustomFields.SingleAsync(f => f.Id == _fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.LongText);
        _db.ChangeTracker.Clear();

        // Exactly six decimal places fits numeric(18,6) and converts cleanly.
        var postRow = await _db.EntityFieldValues.SingleAsync(v => v.Id == postRowId);
        postRow.ValueLongText = "0.123456";
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var ok = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );
        ok.IsSuccess.Should().BeTrue();
        var updatedPost = await _db.EntityFieldValues.SingleAsync(v => v.Id == postRowId);
        updatedPost.ValueNumber.Should().Be(0.123456m);
        updatedPost.ValueLongText.Should().BeNull();
    }

    [Fact]
    public async Task Rollback_RefusesWholeRunAtomically_WhenAnySnapshotIsUnreadable()
    {
        var verId = SeedField(CustomFieldValueType.Number);
        var validRowId = Guid.NewGuid();
        var corruptRowId = Guid.NewGuid();
        _db.EntityFieldValues.AddRange(
            new EntityFieldValue
            {
                Id = validRowId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 5m,
            },
            new EntityFieldValue
            {
                Id = corruptRowId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = _fieldId,
                FieldVersionId = verId,
                ValueNumber = 6m,
            }
        );
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var change = await ChangeHandler()
            .Handle(
                new ChangeFieldTypeCommand(EncFieldId, CustomFieldValueType.Text, false),
                CancellationToken.None
            );
        change.IsSuccess.Should().BeTrue();
        _db.ChangeTracker.Clear();

        var corruptSnap = await _db.FieldValueSnapshots.SingleAsync(s =>
            s.EntityFieldValueId == corruptRowId
        );
        corruptSnap.PriorStateJson = "{not-valid-json";
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var rollback = await RollbackHandler()
            .Handle(
                new RollbackFieldTypeChangeCommand(change.Value.JobRunId),
                CancellationToken.None
            );

        rollback.IsSuccess.Should().BeFalse();
        rollback.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        (await _db.CustomFields.SingleAsync(f => f.Id == _fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Text);
        var validRowAfter = await _db.EntityFieldValues.SingleAsync(v => v.Id == validRowId);
        validRowAfter.ValueText.Should().Be("5");
        validRowAfter.ValueNumber.Should().BeNull();
    }
}
