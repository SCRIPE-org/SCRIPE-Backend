using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.FieldVersions;
using CustomFields.Application.TypeChange;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// Regression tests verifying option-set preservation during twin repair, soft-delete vs.
/// stale-snapshot concurrency tokens, visibility rule vs. version lifecycle serialization, and
/// conditional relational DateOnly migration.
/// </summary>
public sealed class CustomFieldsConcurrencyAndLifecycleTests
{
    private static SqlServerCustomFieldsDbContext CreateSqliteContext(
        SqliteConnection connection,
        Guid? tenantId,
        bool isSuperAdmin = false
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerCustomFieldsDbContext>()
            .UseSqlite(connection)
            .Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId ?? Guid.Empty);
        currentUser.IsSuperAdmin.Returns(isSuperAdmin);
        currentUser.Id.Returns(Guid.NewGuid());

        return new SqlServerCustomFieldsDbContext(options, new DatabaseOptions(), currentUser);
    }

    [Fact]
    public async Task RepairTwins_PreservesOptionSetBoundOptions_WhenVersionHasOptionSetVersionId()
    {
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var setVersionId = Guid.NewGuid();
        var optionSetItemId = Guid.NewGuid();

        var source = new CustomField
        {
            Id = fieldId,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            Key = "tier",
            LabelEn = "Updated Tier",
            ValueType = CustomFieldValueType.Select,
            Options = "[\"Bronze\"]",
            IsActive = true,
        };
        var twin = new FieldDefinition
        {
            Id = fieldId,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            StableKey = "tier",
            LabelEn = "Old Tier",
            Status = FieldDefinitionStatus.Published,
            IsActive = true,
        };
        var version = new FieldVersion
        {
            Id = versionId,
            FieldDefinitionId = fieldId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
            ValueType = CustomFieldValueType.Select,
            OptionSetVersionId = setVersionId,
        };
        var setBoundOption = new FieldOption
        {
            Id = Guid.NewGuid(),
            FieldVersionId = versionId,
            OptionSetItemId = optionSetItemId,
            Key = "gold",
            LabelEn = "Gold",
            Status = FieldOptionStatus.Active,
            SortOrder = 0,
        };

        var customFields = Substitute.For<ICustomFieldRepository>();
        var fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
        var fieldVersions = Substitute.For<IFieldVersionRepository>();
        var fieldOptions = Substitute.For<IFieldOptionRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(true);

        customFields.GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>()).Returns([source]);
        fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([twin]);
        fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([version]);
        fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([setBoundOption]);

        var services = new ServiceCollection();
        services.AddScoped<IFieldDefinitionRepository>(_ => fieldDefinitions);
        services.AddScoped<IFieldVersionRepository>(_ => fieldVersions);
        services.AddScoped<IFieldOptionRepository>(_ => fieldOptions);
        services.AddScoped<ICustomFieldsUnitOfWork>(_ => uow);
        using var provider = services.BuildServiceProvider();

        var registry = Substitute.For<IValueTypeHandlerRegistry>();
        registry.OwnsOptions(CustomFieldValueType.Select).Returns(true);
        var handler = new RepairFieldDefinitionTwinsCommandHandler(
            customFields,
            fieldDefinitions,
            fieldVersions,
            fieldOptions,
            registry,
            currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<RepairFieldDefinitionTwinsCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new RepairFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsRepaired.Should().Be(1);
        fieldDefinitions.Received(1).UpdateMirroredFields(twin);
        fieldVersions.Received(1).Update(version);
        setBoundOption.Status.Should().Be(FieldOptionStatus.Active);
        setBoundOption.OptionSetItemId.Should().Be(optionSetItemId);
        fieldOptions.DidNotReceiveWithAnyArgs().Update(default!);
        await fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    [Fact]
    public async Task SQLite_SoftDeleteWithConcurrencyToken_PreventsStaleRepairFromRevivingTwin()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var defId = Guid.NewGuid();
        var initialStamp = Guid.NewGuid();

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = defId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "badge",
                    LabelEn = "Badge",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = initialStamp,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Capture a stale untracked snapshot before the soft-delete happens.
        FieldDefinition staleTwinSnapshot;
        await using (var repairReader = CreateSqliteContext(connection, tenantId))
        {
            var repo = new FieldDefinitionRepository(repairReader);
            staleTwinSnapshot = (
                await repo.GetByIdsIgnoringTenantAsync([defId], CancellationToken.None)
            ).Single();
        }

        // Concurrent DeleteCustomField / Sweep soft-deletes the twin and rotates ConcurrencyStamp.
        await using (var deleter = CreateSqliteContext(connection, tenantId))
        {
            var repo = new FieldDefinitionRepository(deleter);
            var tracked = await repo.GetByIdAsync(defId);
            tracked.Should().NotBeNull();
            repo.SoftDeleteWithConcurrencyToken(tracked!);
            await deleter.SaveChangesAsync();
        }

        // Stale repair attempts to mirror metadata using the pre-delete ConcurrencyStamp.
        await using (var repairWriter = CreateSqliteContext(connection, tenantId))
        {
            var repo = new FieldDefinitionRepository(repairWriter);
            staleTwinSnapshot.LabelEn = "Mutated After Delete";
            repo.UpdateMirroredFields(staleTwinSnapshot);

            var failed = false;
            try
            {
                await repairWriter.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                failed = true;
            }

            failed.Should().BeTrue();
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        var stored = await verify
            .FieldDefinitions.IgnoreQueryFilters()
            .SingleAsync(d => d.Id == defId);
        stored.IsDeleted.Should().BeTrue();
        stored.LabelEn.Should().Be("Badge");
    }

    [Fact]
    public async Task SQLite_VisibilityRuleCreate_AndVersionDraft_SerializeOnDefinitionStamp()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var verId = Guid.NewGuid();

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "vip",
                    LabelEn = "VIP",
                    ValueType = CustomFieldValueType.Text,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "vip",
                    LabelEn = "VIP",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = verId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Text,
                    Status = FieldVersionStatus.Published,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Simulate interleaved pre-save reads: Draft creation reads twin while Rule creation
        // commits first and bumps FieldDefinition.ConcurrencyStamp.
        await using var draftDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true);
        await using var ruleDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true);

        var draftTwinRepo = new FieldDefinitionRepository(draftDb);
        var ruleTwinRepo = new FieldDefinitionRepository(ruleDb);
        var draftTwin = (
            await draftTwinRepo.FindAsync(d => d.Id == fieldId, CancellationToken.None)
        ).Single();
        var ruleTwin = await ruleTwinRepo.GetByIdAsync(fieldId);

        // Rule commit wins first.
        ruleDb.FieldVisibilityRules.Add(
            new FieldVisibilityRule
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FieldVersionId = verId,
                RuleType = FieldVisibilityRuleType.Context,
                ExpressionJson =
                    "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"a\",\"operator\":\"equals\",\"value\":\"b\"}}",
                Priority = 1,
                ConcurrencyStamp = Guid.NewGuid(),
            }
        );
        ruleTwinRepo.AdvanceConcurrencyStamp(ruleTwin!);
        await ruleDb.SaveChangesAsync();

        // Draft attempt loaded stale ConcurrencyStamp and must fail with concurrency conflict.
        draftDb.FieldVersions.Add(
            new FieldVersion
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FieldDefinitionId = fieldId,
                VersionNumber = 2,
                ValueType = CustomFieldValueType.Text,
                Status = FieldVersionStatus.Draft,
            }
        );
        draftTwinRepo.AdvanceConcurrencyStamp(draftTwin);

        var uow = new CustomFieldsUnitOfWork(draftDb);
        Exception? thrown = null;
        try
        {
            await uow.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        thrown.Should().NotBeNull();
        uow.IsConcurrencyConflict(thrown!).Should().BeTrue();
    }

    [Fact]
    public async Task PublishFieldVersion_Refuses_WhenAnotherTenantAddedRuleToIncumbentAfterDraft()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var twinId = Guid.NewGuid();
        var incumbentId = Guid.NewGuid();
        var draftId = Guid.NewGuid();

        var field = new CustomField
        {
            Id = fieldId,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            Key = "tier",
            LabelEn = "Tier",
            ValueType = CustomFieldValueType.Text,
            IsGloballyAvailable = true,
        };
        var twin = new FieldDefinition
        {
            Id = twinId,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            StableKey = "tier",
            LabelEn = "Tier",
            Status = FieldDefinitionStatus.Published,
        };
        var incumbent = new FieldVersion
        {
            Id = incumbentId,
            FieldDefinitionId = twinId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
            ValueType = CustomFieldValueType.Text,
        };
        var draft = new FieldVersion
        {
            Id = draftId,
            FieldDefinitionId = twinId,
            VersionNumber = 2,
            Status = FieldVersionStatus.Draft,
            ValueType = CustomFieldValueType.Text,
        };

        var tenantARuleOnIncumbent = new FieldVisibilityRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            FieldVersionId = incumbentId,
            ExpressionJson = "{}",
        };
        var tenantBRuleOnIncumbent = new FieldVisibilityRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            FieldVersionId = incumbentId,
            ExpressionJson = "{}",
        };
        // Draft only carries Tenant A's rule -- Tenant B's rule would be silently orphaned.
        var tenantARuleOnDraft = new FieldVisibilityRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            FieldVersionId = draftId,
            ExpressionJson = "{}",
        };

        var fields = Substitute.For<ICustomFieldRepository>();
        var definitions = Substitute.For<IFieldDefinitionRepository>();
        var versions = Substitute.For<IFieldVersionRepository>();
        var rules = Substitute.For<IFieldVisibilityRuleRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var enc = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var clock = Substitute.For<IDateTimeProvider>();

        currentUser.IsSuperAdmin.Returns(true);
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        enc.TryDecrypt("enc").Returns(fieldId);
        fields.GetByIdAsync(fieldId, Arg.Any<CancellationToken>()).Returns(field);
        definitions
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<FieldDefinition, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([twin]);
        versions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([incumbent, draft]);
        rules
            .GetByVersionIdsIgnoringTenantAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(draftId)),
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantARuleOnDraft]);
        rules
            .GetByVersionIdsIgnoringTenantAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(incumbentId)),
                Arg.Any<CancellationToken>()
            )
            .Returns([tenantARuleOnIncumbent, tenantBRuleOnIncumbent]);

        var handler = new PublishFieldVersionCommandHandler(
            fields,
            definitions,
            versions,
            rules,
            uow,
            enc,
            currentUser,
            clock,
            NullLogger<PublishFieldVersionCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new PublishFieldVersionCommand("enc"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await uow.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task SQLite_StampDateOnlyConditionally_PreservesConcurrentDateEditAndUpdatesMatchingRows()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();

        var originalDate = new DateTime(2026, 2, 3, 12, 0, 0, DateTimeKind.Utc);
        var concurrentNewDate = new DateTime(2026, 9, 14, 12, 0, 0, DateTimeKind.Utc);
        var legacyUnchangedId = Guid.NewGuid();
        var legacyConcurrentId = Guid.NewGuid();
        var typedUnchangedId = Guid.NewGuid();
        var typedConcurrentId = Guid.NewGuid();
        var originalStamp = Guid.NewGuid();

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "dob",
                    LabelEn = "DOB",
                    ValueType = CustomFieldValueType.Date,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "dob",
                    LabelEn = "DOB",
                    Status = FieldDefinitionStatus.Published,
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Date,
                    Status = FieldVersionStatus.Published,
                }
            );
            seed.CustomFieldValues.AddRange(
                new CustomFieldValue
                {
                    Id = legacyUnchangedId,
                    TenantId = tenantId,
                    CustomFieldId = fieldId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    ValueDate = originalDate,
                },
                new CustomFieldValue
                {
                    Id = legacyConcurrentId,
                    TenantId = tenantId,
                    CustomFieldId = fieldId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    ValueDate = concurrentNewDate,
                }
            );
            seed.EntityFieldValues.AddRange(
                new EntityFieldValue
                {
                    Id = typedUnchangedId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueDate = originalDate,
                    ConcurrencyStamp = originalStamp,
                },
                new EntityFieldValue
                {
                    Id = typedConcurrentId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueDate = concurrentNewDate,
                    ConcurrencyStamp = originalStamp,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Batch read had seen originalDate on all 4 rows; meanwhile concurrent rows moved to
        // concurrentNewDate before StampDateOnlyConditionallyAsync executes.
        await using (
            var worker = CreateSqliteContext(connection, tenantId: null, isSuperAdmin: true)
        )
        {
            var cfvRepo = new CustomFieldValueRepository(worker);
            var efvRepo = new EntityFieldValueRepository(worker);

            var cfvResult = await cfvRepo.StampDateOnlyConditionallyAsync(
                [
                    new(legacyUnchangedId, tenantId, originalDate, new DateOnly(2026, 2, 3)),
                    new(legacyConcurrentId, tenantId, originalDate, new DateOnly(2026, 2, 3)),
                ],
                CancellationToken.None
            );
            var efvResult = await efvRepo.StampDateOnlyConditionallyAsync(
                [
                    new(typedUnchangedId, tenantId, originalDate, new DateOnly(2026, 2, 3)),
                    new(typedConcurrentId, tenantId, originalDate, new DateOnly(2026, 2, 3)),
                ],
                CancellationToken.None
            );

            cfvResult.MovedCount.Should().Be(1);
            cfvResult.StaleOrSkippedIds.Should().BeEquivalentTo([legacyConcurrentId]);
            efvResult.MovedCount.Should().Be(1);
            efvResult.StaleOrSkippedIds.Should().BeEquivalentTo([typedConcurrentId]);
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        var cfvRows = await verify
            .CustomFieldValues.IgnoreQueryFilters()
            .ToDictionaryAsync(v => v.Id);
        cfvRows[legacyUnchangedId].ValueDateOnly.Should().Be(new DateOnly(2026, 2, 3));
        cfvRows[legacyConcurrentId].ValueDate.Should().Be(concurrentNewDate);
        cfvRows[legacyConcurrentId].ValueDateOnly.Should().BeNull();

        var efvRows = await verify
            .EntityFieldValues.IgnoreQueryFilters()
            .ToDictionaryAsync(v => v.Id);
        efvRows[typedUnchangedId].ValueDateOnly.Should().Be(new DateOnly(2026, 2, 3));
        efvRows[typedConcurrentId].ValueDate.Should().Be(concurrentNewDate);
        efvRows[typedConcurrentId].ValueDateOnly.Should().BeNull();
        efvRows[typedConcurrentId].ConcurrencyStamp.Should().Be(originalStamp);
    }

    [Fact]
    public async Task SQLite_ExpireRunsForFieldIgnoringTenant_DoesNotThrowWhenSnapshotConcurrentlyPurged()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var oldRunId = Guid.NewGuid();
        var activeRunId = Guid.NewGuid();
        var deletedSnapId = Guid.NewGuid();
        var remainingSnapId = Guid.NewGuid();
        var now = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.FieldValueSnapshots.AddRange(
                new FieldValueSnapshot
                {
                    Id = deletedSnapId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    EntityFieldValueId = Guid.NewGuid(),
                    JobRunId = oldRunId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = now.AddDays(-1),
                    ExpiresAtUtc = now.AddDays(6),
                    IsDeleted = true,
                },
                new FieldValueSnapshot
                {
                    Id = remainingSnapId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    EntityFieldValueId = Guid.NewGuid(),
                    JobRunId = oldRunId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = now.AddDays(-1),
                    ExpiresAtUtc = now.AddDays(6),
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (
            var worker = CreateSqliteContext(connection, tenantId: null, isSuperAdmin: true)
        )
        {
            var repo = new FieldValueSnapshotRepository(worker);
            var expired = await repo.ExpireRunsForFieldIgnoringTenantAsync(
                fieldId,
                activeRunId,
                now,
                CancellationToken.None
            );
            expired.Should().Be(1);
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        var live = await verify
            .FieldValueSnapshots.IgnoreQueryFilters()
            .SingleAsync(s => s.Id == remainingSnapId);
        live.ExpiresAtUtc.Should().Be(now);
    }

    [Fact]
    public async Task SQLite_ConcurrentConversion_InvalidatesInFlightRollback_ViaVersionConcurrencyToken()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var initialVersionStamp = Guid.NewGuid();

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "score",
                    LabelEn = "Score",
                    ValueType = CustomFieldValueType.Text,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "score",
                    LabelEn = "Score",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Text,
                    Status = FieldVersionStatus.Published,
                    ConcurrencyStamp = initialVersionStamp,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Rollback pre-scan reads twin & version stamp S1; concurrent forward conversion rotates
        // twin/version stamps to S2 first; Rollback save with S1 must fail concurrency check.
        await using var rollbackDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true);
        await using var forwardDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true);

        var rbVerRepo = new FieldVersionRepository(rollbackDb);
        var fwVerRepo = new FieldVersionRepository(forwardDb);

        var rbVersion = (await rbVerRepo.GetByDefinitionIdsAsync([fieldId])).Single();
        var fwVersion = (await fwVerRepo.GetByDefinitionIdsAsync([fieldId])).Single();

        fwVerRepo.UpdateValueTypeWithConcurrencyToken(fwVersion, CustomFieldValueType.LongText);
        await forwardDb.SaveChangesAsync();

        rbVerRepo.UpdateValueTypeWithConcurrencyToken(rbVersion, CustomFieldValueType.Number);
        var uow = new CustomFieldsUnitOfWork(rollbackDb);
        Exception? thrown = null;
        try
        {
            await uow.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        thrown.Should().NotBeNull();
        uow.IsConcurrencyConflict(thrown!).Should().BeTrue();
    }

    [Fact]
    public async Task SQLite_ChangeFieldType_RollsBackConversionAndSnapshots_WhenExpiryStepThrows()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var priorRunId = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "rating",
                    LabelEn = "Rating",
                    ValueType = CustomFieldValueType.Number,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "rating",
                    LabelEn = "Rating",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Number,
                    Status = FieldVersionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.EntityFieldValues.Add(
                new EntityFieldValue
                {
                    Id = valueId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueNumber = 42m,
                }
            );
            seed.FieldValueSnapshots.Add(
                new FieldValueSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    JobRunId = priorRunId,
                    EntityFieldValueId = valueId,
                    FieldDefinitionId = fieldId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = t0.AddHours(-1),
                    ExpiresAtUtc = t0.AddDays(6),
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var runDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.IsSuperAdmin.Returns(true);
            currentUser.TenantId.Returns(tenantId);
            var enc = Substitute.For<IIdEncryptionService>();
            enc.TryDecrypt("enc-rating").Returns(fieldId);
            var clock = Substitute.For<IDateTimeProvider>();
            clock.UtcNow.Returns(t0);

            var innerSnapshots = new FieldValueSnapshotRepository(runDb);
            var snapshots = Substitute.For<IFieldValueSnapshotRepository>();
            snapshots
                .AddAsync(Arg.Any<FieldValueSnapshot>(), Arg.Any<CancellationToken>())
                .Returns(ci =>
                    innerSnapshots.AddAsync(
                        ci.Arg<FieldValueSnapshot>(),
                        ci.Arg<CancellationToken>()
                    )
                );
            snapshots
                .ExpireRunsForFieldIgnoringTenantAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<Guid>(),
                    Arg.Any<DateTime>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns<int>(_ => throw new InvalidOperationException("Simulated expiry failure"));

            var handler = new ChangeFieldTypeCommandHandler(
                new CustomFieldRepository(runDb),
                new FieldDefinitionRepository(runDb),
                new FieldVersionRepository(runDb),
                new EntityFieldValueRepository(runDb),
                new EntityFieldValueOptionRepository(runDb),
                snapshots,
                new CustomFieldsUnitOfWork(runDb),
                enc,
                currentUser,
                clock,
                NullLogger<ChangeFieldTypeCommandHandler>.Instance,
                Substitute.For<ILocalizer>()
            );

            Func<Task> act = () =>
                handler.Handle(
                    new ChangeFieldTypeCommand("enc-rating", CustomFieldValueType.Text, false),
                    CancellationToken.None
                );
            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        (await verify.CustomFields.SingleAsync(f => f.Id == fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Number);
        (await verify.FieldVersions.SingleAsync(v => v.Id == versionId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Number);
        var val = await verify.EntityFieldValues.SingleAsync(v => v.Id == valueId);
        val.ValueNumber.Should().Be(42m);
        val.ValueText.Should().BeNull();
        var snaps = await verify
            .FieldValueSnapshots.IgnoreQueryFilters()
            .Where(s => s.FieldDefinitionId == fieldId)
            .ToListAsync();
        snaps.Should().ContainSingle(s => s.JobRunId == priorRunId);
        snaps.Single().ExpiresAtUtc.Should().Be(t0.AddDays(6));
    }

    [Fact]
    public async Task SQLite_ExpireRunsForFieldIgnoringTenant_PreservesNewerRunWithLaterCapturedAtUtc()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var olderRunId = Guid.NewGuid();
        var activeRunId = Guid.NewGuid();
        var newerRunId = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.FieldValueSnapshots.AddRange(
                new FieldValueSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    JobRunId = olderRunId,
                    EntityFieldValueId = valueId,
                    FieldDefinitionId = fieldId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = t0.AddMinutes(-1),
                    ExpiresAtUtc = t0.AddDays(7),
                },
                new FieldValueSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    JobRunId = newerRunId,
                    EntityFieldValueId = valueId,
                    FieldDefinitionId = fieldId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = t0.AddSeconds(5),
                    ExpiresAtUtc = t0.AddDays(7),
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var runDb = CreateSqliteContext(connection, tenantId))
        {
            var repo = new FieldValueSnapshotRepository(runDb);
            var expired = await repo.ExpireRunsForFieldIgnoringTenantAsync(
                fieldId,
                activeRunId,
                t0,
                CancellationToken.None
            );
            expired.Should().Be(1);
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        var older = await verify
            .FieldValueSnapshots.IgnoreQueryFilters()
            .SingleAsync(s => s.JobRunId == olderRunId);
        var newer = await verify
            .FieldValueSnapshots.IgnoreQueryFilters()
            .SingleAsync(s => s.JobRunId == newerRunId);
        older.ExpiresAtUtc.Should().Be(t0);
        newer.ExpiresAtUtc.Should().Be(t0.AddDays(7));
    }

    [Fact]
    public async Task SQLite_ConcurrentConversionWithoutPublishedVersion_InvalidatesInFlightRollback_ViaTwinConcurrencyStamp()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var draftVersionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);
        var initialStamp = Guid.NewGuid();

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "badge",
                    LabelEn = "Badge",
                    ValueType = CustomFieldValueType.Number,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "badge",
                    LabelEn = "Badge",
                    Status = FieldDefinitionStatus.Draft,
                    ConcurrencyStamp = initialStamp,
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = draftVersionId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Number,
                    Status = FieldVersionStatus.Draft,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.EntityFieldValues.Add(
                new EntityFieldValue
                {
                    Id = valueId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = draftVersionId,
                    ValueNumber = 15m,
                }
            );
            await seed.SaveChangesAsync();
        }

        Guid initialRunId;
        await using (var initialDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        {
            var initialHandler = BuildChangeHandler(initialDb, tenantId, fieldId, t0);
            var initialChange = await initialHandler.Handle(
                new ChangeFieldTypeCommand("enc-badge", CustomFieldValueType.Text, false),
                CancellationToken.None
            );
            initialChange.IsSuccess.Should().BeTrue();
            initialRunId = initialChange.Value.JobRunId;
        }

        await using (var rollbackDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        await using (var forwardDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.IsSuperAdmin.Returns(true);
            currentUser.TenantId.Returns(tenantId);
            var clock = Substitute.For<IDateTimeProvider>();
            clock.UtcNow.Returns(t0.AddSeconds(1));

            var innerRbSnapshots = new FieldValueSnapshotRepository(rollbackDb);
            var rbSnapshots = Substitute.For<IFieldValueSnapshotRepository>();
            var hasNewerChecks = 0;
            rbSnapshots
                .GetByJobRunIgnoringTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                .Returns(ci =>
                    innerRbSnapshots.GetByJobRunIgnoringTenantAsync(
                        ci.Arg<Guid>(),
                        ci.Arg<CancellationToken>()
                    )
                );
            rbSnapshots
                .HasNewerRunForFieldIgnoringTenantAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<Guid>(),
                    Arg.Any<DateTime>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    var hasNewer = await innerRbSnapshots.HasNewerRunForFieldIgnoringTenantAsync(
                        ci.ArgAt<Guid>(0),
                        ci.ArgAt<Guid>(1),
                        ci.ArgAt<DateTime>(2),
                        ci.ArgAt<CancellationToken>(3)
                    );
                    if (!hasNewer && ++hasNewerChecks == 2)
                    {
                        var fwHandler = BuildChangeHandler(
                            forwardDb,
                            tenantId,
                            fieldId,
                            t0.AddSeconds(1)
                        );
                        var fwResult = await fwHandler.Handle(
                            new ChangeFieldTypeCommand(
                                "enc-badge",
                                CustomFieldValueType.LongText,
                                false
                            ),
                            CancellationToken.None
                        );
                        fwResult.IsSuccess.Should().BeTrue();
                    }

                    return hasNewer;
                });

            var rbHandler = new RollbackFieldTypeChangeCommandHandler(
                rbSnapshots,
                new EntityFieldValueRepository(rollbackDb),
                new CustomFieldRepository(rollbackDb),
                new FieldDefinitionRepository(rollbackDb),
                new FieldVersionRepository(rollbackDb),
                new CustomFieldsUnitOfWork(rollbackDb),
                currentUser,
                NullLogger<RollbackFieldTypeChangeCommandHandler>.Instance,
                clock: clock
            );

            var rbResult = await rbHandler.Handle(
                new RollbackFieldTypeChangeCommand(initialRunId),
                CancellationToken.None
            );

            rbResult.IsSuccess.Should().BeFalse();
            rbResult.Error!.Code.Should().Be(ErrorCodes.OperationConflict);
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        (await verify.CustomFields.SingleAsync(f => f.Id == fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.LongText);
        (await verify.FieldDefinitions.SingleAsync(d => d.Id == fieldId))
            .ConcurrencyStamp.Should()
            .NotBe(initialStamp);
    }

    private static ChangeFieldTypeCommandHandler BuildChangeHandler(
        CustomFieldsDbContext db,
        Guid tenantId,
        Guid fieldId,
        DateTime utcNow
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSuperAdmin.Returns(true);
        currentUser.TenantId.Returns(tenantId);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-badge").Returns(fieldId);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(utcNow);

        return new ChangeFieldTypeCommandHandler(
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new EntityFieldValueRepository(db),
            new EntityFieldValueOptionRepository(db),
            new FieldValueSnapshotRepository(db),
            new CustomFieldsUnitOfWork(db),
            enc,
            currentUser,
            clock,
            NullLogger<ChangeFieldTypeCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );
    }

    [Fact]
    public async Task SQLite_ChangeFieldType_RestagesAndCommitsAllMutations_WhenExecutionStrategyRetriesAfterSaveChanges()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var priorRunId = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantId))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "badge",
                    LabelEn = "Badge",
                    ValueType = CustomFieldValueType.Number,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    StableKey = "badge",
                    LabelEn = "Badge",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    TenantId = tenantId,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Number,
                    Status = FieldVersionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.EntityFieldValues.Add(
                new EntityFieldValue
                {
                    Id = valueId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueNumber = 42m,
                }
            );
            seed.FieldValueSnapshots.Add(
                new FieldValueSnapshot
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    JobRunId = priorRunId,
                    EntityFieldValueId = valueId,
                    FieldDefinitionId = fieldId,
                    PriorStateJson = "{}",
                    CapturedAtUtc = t0.AddHours(-1),
                    ExpiresAtUtc = t0.AddDays(6),
                }
            );
            await seed.SaveChangesAsync();
        }

        Guid newRunId;
        await using (var runDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        {
            var currentUser = Substitute.For<ICurrentUser>();
            currentUser.IsSuperAdmin.Returns(true);
            currentUser.TenantId.Returns(tenantId);
            var enc = Substitute.For<IIdEncryptionService>();
            enc.TryDecrypt("enc-badge").Returns(fieldId);
            var clock = Substitute.For<IDateTimeProvider>();
            clock.UtcNow.Returns(t0);

            var retryingUow = new RetryingOnceAfterPostSaveFailureUnitOfWork(runDb);
            var handler = new ChangeFieldTypeCommandHandler(
                new CustomFieldRepository(runDb),
                new FieldDefinitionRepository(runDb),
                new FieldVersionRepository(runDb),
                new EntityFieldValueRepository(runDb),
                new EntityFieldValueOptionRepository(runDb),
                new FieldValueSnapshotRepository(runDb),
                retryingUow,
                enc,
                currentUser,
                clock,
                NullLogger<ChangeFieldTypeCommandHandler>.Instance,
                Substitute.For<ILocalizer>()
            );

            var result = await handler.Handle(
                new ChangeFieldTypeCommand("enc-badge", CustomFieldValueType.Text, false),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            retryingUow.Attempts.Should().Be(2);
            newRunId = result.Value.JobRunId;
        }

        await using var verify = CreateSqliteContext(connection, tenantId);
        (await verify.CustomFields.SingleAsync(f => f.Id == fieldId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Text);
        (await verify.FieldVersions.SingleAsync(v => v.Id == versionId))
            .ValueType.Should()
            .Be(CustomFieldValueType.Text);
        var val = await verify.EntityFieldValues.SingleAsync(v => v.Id == valueId);
        decimal.Parse(val.ValueText!, System.Globalization.CultureInfo.InvariantCulture)
            .Should()
            .Be(42m);
        val.ValueNumber.Should().BeNull();
        var snaps = await verify
            .FieldValueSnapshots.IgnoreQueryFilters()
            .Where(s => s.FieldDefinitionId == fieldId)
            .ToListAsync();
        snaps.Single(s => s.JobRunId == priorRunId).ExpiresAtUtc.Should().Be(t0);
        snaps.Should().ContainSingle(s => s.JobRunId == newRunId);
    }

    [Fact]
    public async Task SQLite_ChangeFieldType_DoesNotStampPlatformTwin_WhenTenantFieldHasNoTwinOfItsOwn()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var platformTwinId = Guid.NewGuid();
        var tenantFieldId = Guid.NewGuid();
        var platStamp = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantId: null))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = platformTwinId,
                    TenantId = null,
                    EntityTypeKey = "contacts.person",
                    StableKey = "badge",
                    LabelEn = "Platform Badge",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = platStamp,
                }
            );
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = tenantFieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "contacts.person",
                    Key = "badge",
                    LabelEn = "Tenant Badge",
                    ValueType = CustomFieldValueType.Number,
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var tenantDb = CreateSqliteContext(connection, tenantId, isSuperAdmin: true))
        {
            var handler = BuildChangeHandler(tenantDb, tenantId, tenantFieldId, t0);
            var res = await handler.Handle(
                new ChangeFieldTypeCommand("enc-badge", CustomFieldValueType.Text, false),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
        }

        await using var verify = CreateSqliteContext(connection, tenantId: null);
        (
            await verify
                .FieldDefinitions.IgnoreQueryFilters()
                .SingleAsync(d => d.Id == platformTwinId)
        )
            .ConcurrencyStamp.Should()
            .Be(platStamp);
    }

    [Fact]
    public async Task SQLite_RollbackFieldTypeChange_RefusesCrossTenantAndPlatformAccess_ToTenantOwnedRun()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var valueId = Guid.NewGuid();
        var t0 = new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc);

        await using (var seed = CreateSqliteContext(connection, tenantA))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.CustomFields.Add(
                new CustomField
                {
                    Id = fieldId,
                    TenantId = tenantA,
                    EntityTypeKey = "contacts.person",
                    Key = "badge",
                    LabelEn = "Badge",
                    ValueType = CustomFieldValueType.Number,
                }
            );
            seed.FieldDefinitions.Add(
                new FieldDefinition
                {
                    Id = fieldId,
                    TenantId = tenantA,
                    EntityTypeKey = "contacts.person",
                    StableKey = "badge",
                    LabelEn = "Badge",
                    Status = FieldDefinitionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.FieldVersions.Add(
                new FieldVersion
                {
                    Id = versionId,
                    TenantId = tenantA,
                    FieldDefinitionId = fieldId,
                    VersionNumber = 1,
                    ValueType = CustomFieldValueType.Number,
                    Status = FieldVersionStatus.Published,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
            seed.EntityFieldValues.Add(
                new EntityFieldValue
                {
                    Id = valueId,
                    TenantId = tenantA,
                    EntityTypeKey = "contacts.person",
                    OwnerEntityId = Guid.NewGuid(),
                    FieldDefinitionId = fieldId,
                    FieldVersionId = versionId,
                    ValueNumber = 42m,
                }
            );
            await seed.SaveChangesAsync();
        }

        Guid runA;
        await using (var dbA = CreateSqliteContext(connection, tenantA, isSuperAdmin: true))
        {
            var change = await BuildChangeHandler(dbA, tenantA, fieldId, t0)
                .Handle(
                    new ChangeFieldTypeCommand("enc-badge", CustomFieldValueType.Text, false),
                    CancellationToken.None
                );
            change.IsSuccess.Should().BeTrue();
            runA = change.Value.JobRunId;
        }

        // Cross-tenant admin (Tenant B) must be refused without touching Tenant A data.
        await using (var dbB = CreateSqliteContext(connection, tenantB, isSuperAdmin: true))
        {
            var userB = Substitute.For<ICurrentUser>();
            userB.IsSuperAdmin.Returns(true);
            userB.TenantId.Returns(tenantB);
            var rbB = BuildRollbackHandler(dbB, userB, t0);
            var deniedB = await rbB.Handle(
                new RollbackFieldTypeChangeCommand(runA),
                CancellationToken.None
            );
            deniedB.IsSuccess.Should().BeFalse();
            deniedB.Error.Code.Should().Be(ErrorCodes.NotFound);
        }

        // Platform admin (TenantId == null) must NOT silently bypass Tenant A ownership either.
        await using (
            var dbPlat = CreateSqliteContext(connection, tenantId: null, isSuperAdmin: true)
        )
        {
            var userPlat = Substitute.For<ICurrentUser>();
            userPlat.IsSuperAdmin.Returns(true);
            userPlat.IsSystemProtectedAdmin.Returns(true);
            userPlat.TenantId.Returns((Guid?)null);
            userPlat.ClaimTenantId.Returns((Guid?)null);
            var rbPlat = BuildRollbackHandler(dbPlat, userPlat, t0);
            var deniedPlat = await rbPlat.Handle(
                new RollbackFieldTypeChangeCommand(runA),
                CancellationToken.None
            );
            deniedPlat.IsSuccess.Should().BeFalse();
            deniedPlat.Error.Code.Should().Be(ErrorCodes.NotFound);
        }

        // Verify Tenant A data remained intact, then confirm Tenant A owner can still roll back.
        await using (var verifyMid = CreateSqliteContext(connection, tenantA))
        {
            (await verifyMid.CustomFields.SingleAsync(f => f.Id == fieldId))
                .ValueType.Should()
                .Be(CustomFieldValueType.Text);
            var midVal = await verifyMid.EntityFieldValues.SingleAsync(v => v.Id == valueId);
            decimal.Parse(midVal.ValueText!, System.Globalization.CultureInfo.InvariantCulture)
                .Should()
                .Be(42m);
        }

        await using (var dbAOwner = CreateSqliteContext(connection, tenantA, isSuperAdmin: true))
        {
            var userA = Substitute.For<ICurrentUser>();
            userA.IsSuperAdmin.Returns(true);
            userA.TenantId.Returns(tenantA);
            var ok = await BuildRollbackHandler(dbAOwner, userA, t0)
                .Handle(new RollbackFieldTypeChangeCommand(runA), CancellationToken.None);
            ok.IsSuccess.Should().BeTrue();
            ok.Value.TypeReverted.Should().BeTrue();
            ok.Value.Restored.Should().Be(1);
        }
    }

    private static RollbackFieldTypeChangeCommandHandler BuildRollbackHandler(
        CustomFieldsDbContext db,
        ICurrentUser currentUser,
        DateTime utcNow
    )
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(utcNow);
        return new RollbackFieldTypeChangeCommandHandler(
            new FieldValueSnapshotRepository(db),
            new EntityFieldValueRepository(db),
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new CustomFieldsUnitOfWork(db),
            currentUser,
            NullLogger<RollbackFieldTypeChangeCommandHandler>.Instance,
            clock: clock
        );
    }

    private sealed class RetryingOnceAfterPostSaveFailureUnitOfWork(CustomFieldsDbContext context)
        : ICustomFieldsUnitOfWork
    {
        private readonly CustomFieldsUnitOfWork _inner = new(context);
        public int Attempts { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
            _inner.SaveChangesAsync(ct);

        public Task BeginTransactionAsync(CancellationToken ct = default) =>
            _inner.BeginTransactionAsync(ct);

        public Task BeginTransactionAsync(
            System.Data.IsolationLevel isolationLevel,
            CancellationToken ct = default
        ) => _inner.BeginTransactionAsync(isolationLevel, ct);

        public Task CommitTransactionAsync(CancellationToken ct = default) =>
            _inner.CommitTransactionAsync(ct);

        public Task RollbackTransactionAsync(CancellationToken ct = default) =>
            _inner.RollbackTransactionAsync(ct);

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken ct = default
        )
        {
            await ExecuteInTransactionAsync<object?>(
                async token =>
                {
                    await operation(token);
                    return null;
                },
                ct
            );
        }

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken ct = default
        )
        {
            while (true)
            {
                Attempts++;
                await using var tx = await context.Database.BeginTransactionAsync(ct);
                try
                {
                    var result = await operation(ct);
                    if (Attempts == 1)
                    {
                        throw new TimeoutException(
                            "Simulated transient failure after SaveChangesAsync."
                        );
                    }

                    await tx.CommitAsync(ct);
                    return result;
                }
                catch (TimeoutException) when (Attempts == 1)
                {
                    await tx.RollbackAsync(CancellationToken.None);
                }
            }
        }

        public bool IsUniqueConstraintViolation(Exception exception) =>
            _inner.IsUniqueConstraintViolation(exception);

        public bool IsConcurrencyConflict(Exception exception) =>
            _inner.IsConcurrencyConflict(exception);

        public void ResetTracker() => _inner.ResetTracker();

        public void Dispose() => _inner.Dispose();

        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }
}
