using System.Data.Common;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Infrastructure.Database;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Compliance;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Compliance;

public sealed class CustomFieldsDsrOwnerIsolationTests
{
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    [Theory]
    [InlineData(SubjectType.User, "identity.user")]
    [InlineData(SubjectType.CustomerAccount, "identity.customer-account")]
    public async Task Export_UsesSubjectTypeAndTenantForBothStoresAndLabels(
        SubjectType type,
        string key
    )
    {
        await using var db = await CreateDatabaseAsync();
        var target = await SeedCollisionsAsync(db, key);
        var section = await Provider(db).ExportUserDataAsync(SubjectId, type, TenantId);

        var data = JsonSerializer.SerializeToElement(section.Data);
        foreach (var store in new[] { "values", "legacyValues" })
        {
            var value = Assert.Single(data.GetProperty(store).EnumerateArray());
            Assert.Equal(key, value.GetProperty("EntityTypeKey").GetString());
            Assert.Equal(target.ToString(), value.GetProperty("ValueText").GetString());
        }

        var label = Assert.Single(data.GetProperty("fieldLabels").EnumerateArray());
        Assert.Equal(target.ToString(), label.GetProperty("LabelEn").GetString());
    }

    [Theory]
    [InlineData(SubjectType.User, "identity.user")]
    [InlineData(SubjectType.CustomerAccount, "identity.customer-account")]
    public async Task Erasure_RemovesOnlyTypedOwnerAndItsOptions_AndIsIdempotent(
        SubjectType type,
        string key
    )
    {
        await using var db = await CreateDatabaseAsync();
        var target = await SeedCollisionsAsync(db, key);
        var survivors = await db
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v => v.Id != target)
            .Select(v => v.Id)
            .ToListAsync();

        var first = await EraseAsync(db, type);
        Assert.True(first.Success, first.Error);
        Assert.Equal(3, first.FieldsAnonymized);
        var repeat = await EraseAsync(db, type);
        Assert.True(repeat.Success, repeat.Error);
        Assert.Equal(0, repeat.FieldsAnonymized);
        await AssertOwnersAsync(db, survivors);
    }

    [Fact]
    public async Task Erasure_RefusesInconsistentChildTenantBeforeCascade()
    {
        await using var db = await CreateDatabaseAsync();
        var id = AddOwner(db, "identity.user", TenantId, SubjectId, optionTenant: Guid.NewGuid());
        await db.SaveChangesAsync();

        var result = await EraseAsync(db, SubjectType.User);

        Assert.False(result.Success);
        await AssertOwnersAsync(db, [id]);
    }

    [Fact]
    public async Task UnknownSubjectType_CannotFallBackToEitherPrincipal()
    {
        await using var db = await CreateDatabaseAsync();
        var id = AddOwner(db, "identity.customer-account", TenantId, SubjectId);
        await db.SaveChangesAsync();

        var unknown = (SubjectType)99;
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            Provider(db).ExportUserDataAsync(SubjectId, unknown, TenantId)
        );
        Assert.False((await EraseAsync(db, unknown)).Success);
        await AssertOwnersAsync(db, [id]);
    }

    [Fact]
    public async Task Cancellation_PropagatesWithoutMutation()
    {
        await using var db = await CreateDatabaseAsync();
        var id = AddOwner(db, "identity.user", TenantId, SubjectId);
        await db.SaveChangesAsync();
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Provider(db).ExportUserDataAsync(SubjectId, SubjectType.User, TenantId, cancelled)
        );
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            EraseAsync(db, SubjectType.User, cancelled)
        );
        await AssertOwnersAsync(db, [id]);
    }

    [Fact]
    public async Task Erasure_CancellationAfterDeletingOptions_RollsBackEveryStore()
    {
        using var cancellation = new CancellationTokenSource();
        await using var db = await CreateDatabaseAsync(new CancelAfterDelete(cancellation));
        var id = AddOwner(db, "identity.customer-account", TenantId, SubjectId);
        await db.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            EraseAsync(db, SubjectType.CustomerAccount, cancellation.Token)
        );

        Assert.True(cancellation.IsCancellationRequested);
        await AssertOwnersAsync(db, [id]);
    }

    [Fact]
    public async Task ErasureCancellationRestoresDeletedOptionsBeforeCallerCommit()
    {
        using var cancellation = new CancellationTokenSource();
        await using var db = await CreateDatabaseAsync(new CancelAfterDelete(cancellation));
        var id = AddOwner(db, "identity.user", TenantId, SubjectId);
        await db.SaveChangesAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            EraseAsync(db, SubjectType.User, cancellation.Token)
        );
        Assert.True(cancellation.IsCancellationRequested);
        await transaction.CommitAsync();
        await AssertOwnersAsync(db, [id]);
    }

    private sealed class CancelAfterDelete(CancellationTokenSource cancellation)
        : DbCommandInterceptor
    {
        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            int result,
            CancellationToken cancellationToken = default
        )
        {
            if (eventData.CommandSource == CommandSource.ExecuteDelete && result > 0)
                cancellation.Cancel();
            return ValueTask.FromResult(result);
        }
    }

    private static CustomFieldsUserDataProvider Provider(CustomFieldsDbContext db) =>
        new(db, NullLogger<CustomFieldsUserDataProvider>.Instance);

    private static Task<AnonymizationResult> EraseAsync(
        CustomFieldsDbContext db,
        SubjectType type,
        CancellationToken ct = default
    ) =>
        new CustomFieldsUserDataAnonymizer(
            db,
            NullLogger<CustomFieldsUserDataAnonymizer>.Instance
        ).AnonymizeUserDataAsync(SubjectId, type, "unused", TenantId, ct);

    private static async Task<CustomFieldsDbContext> CreateDatabaseAsync(
        params IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
            .UseSqlite("Data Source=:memory:")
            .AddInterceptors(interceptors)
            .Options;
        var db = new SqlServerCustomFieldsDbContext(
            options,
            new DatabaseOptions(),
            Substitute.For<ICurrentUser>()
        );
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task AssertOwnersAsync(CustomFieldsDbContext db, List<Guid> expected)
    {
        var values = await db
            .EntityFieldValues.IgnoreQueryFilters()
            .Select(v => v.Id)
            .ToListAsync();
        var legacy = await db
            .CustomFieldValues.IgnoreQueryFilters()
            .Select(v => v.Id)
            .ToListAsync();
        var options = await db
            .EntityFieldValueOptions.IgnoreQueryFilters()
            .Select(o => o.EntityFieldValueId)
            .ToListAsync();
        Assert.Equal(expected.Order(), values.Order());
        Assert.Equal(expected.Order(), legacy.Order());
        Assert.Equal(expected.Order(), options.Order());
    }

    private static async Task<Guid> SeedCollisionsAsync(CustomFieldsDbContext db, string key)
    {
        var other = key == "identity.user" ? "identity.customer-account" : "identity.user";
        var target = AddOwner(db, key, TenantId, SubjectId);
        AddOwner(db, other, TenantId, SubjectId);
        AddOwner(db, "contacts.person", TenantId, SubjectId);
        AddOwner(db, key, Guid.NewGuid(), SubjectId);
        AddOwner(db, key, TenantId, Guid.NewGuid());
        await db.SaveChangesAsync();
        return target;
    }

    private static Guid AddOwner(
        CustomFieldsDbContext db,
        string key,
        Guid tenant,
        Guid owner,
        Guid? optionTenant = null
    )
    {
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var fieldKey = "note_" + id.ToString("N");
        db.CustomFields.Add(
            new CustomField
            {
                Id = fieldId,
                TenantId = tenant,
                EntityTypeKey = key,
                Key = fieldKey,
                LabelEn = id.ToString(),
                ValueType = CustomFieldValueType.MultiSelect,
            }
        );
        db.FieldDefinitions.Add(
            new FieldDefinition
            {
                Id = fieldId,
                TenantId = tenant,
                EntityTypeKey = key,
                StableKey = fieldKey,
                LabelEn = id.ToString(),
                Status = FieldDefinitionStatus.Published,
                ConcurrencyStamp = Guid.NewGuid(),
            }
        );
        db.FieldVersions.Add(
            new FieldVersion
            {
                Id = versionId,
                TenantId = tenant,
                FieldDefinitionId = fieldId,
                VersionNumber = 1,
                Status = FieldVersionStatus.Published,
                ValueType = CustomFieldValueType.MultiSelect,
            }
        );
        db.FieldOptions.Add(
            new FieldOption
            {
                Id = optionId,
                TenantId = tenant,
                FieldVersionId = versionId,
                Key = "selected",
                LabelEn = id.ToString(),
            }
        );
        db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = id,
                TenantId = tenant,
                EntityTypeKey = key,
                OwnerEntityId = owner,
                FieldDefinitionId = fieldId,
                FieldVersionId = versionId,
                ValueText = id.ToString(),
            }
        );
        db.EntityFieldValueOptions.Add(
            new EntityFieldValueOption
            {
                Id = Guid.NewGuid(),
                TenantId = optionTenant ?? tenant,
                EntityFieldValueId = id,
                FieldOptionId = optionId,
                OptionLabelSnapshot = id.ToString(),
            }
        );
        db.CustomFieldValues.Add(
            new CustomFieldValue
            {
                Id = id,
                TenantId = tenant,
                EntityTypeKey = key,
                OwnerEntityId = owner,
                CustomFieldId = fieldId,
                ValueText = id.ToString(),
            }
        );
        return id;
    }
}
