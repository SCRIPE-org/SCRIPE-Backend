using AstraFlow.Assertions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace API.IntegrationTests.RowLevelSecurity;

public sealed partial class RlsCustomFieldsOpsAcceptanceTests
{
    [RlsPostgreSqlFact]
    public async Task MoveDateValuesToDateOnly_AsPlatformSuperAdmin_Migrates502TenantRowsPerStoreAndPlatformRows()
    {
        const string entityTypeKey = "crm.lead";
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var dateDefId = Guid.NewGuid();
        var dateVerId = Guid.NewGuid();
        var dtDefId = Guid.NewGuid();
        var dtVerId = Guid.NewGuid();
        var defIds = new[] { dateDefId, dtDefId };

        var expectedDay = new DateOnly(2026, 3, 15);
        var expectedUtc = new DateTime(2026, 3, 15, 22, 30, 0, DateTimeKind.Utc);
        var migratedLegacyIds = new List<Guid>(504);
        var migratedTypedIds = new List<Guid>(504);
        var dtControlLegacy = Guid.NewGuid();
        var dtControlTyped = Guid.NewGuid();
        var allValueIds = new List<Guid>(1012) { dtControlLegacy, dtControlTyped };

        try
        {
            await using (
                var cfMig = _dbFixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>()
            )
            {
                cfMig.CustomFields.AddRange(
                    NewField(
                        dateDefId,
                        null,
                        true,
                        entityTypeKey,
                        $"dt_{suffix}",
                        CustomFieldValueType.Date
                    ),
                    NewField(
                        dtDefId,
                        null,
                        true,
                        entityTypeKey,
                        $"dtm_{suffix}",
                        CustomFieldValueType.DateTime
                    )
                );
                cfMig.FieldDefinitions.AddRange(
                    NewDefinition(dateDefId, null, entityTypeKey, $"dt_{suffix}"),
                    NewDefinition(dtDefId, null, entityTypeKey, $"dtm_{suffix}")
                );
                cfMig.FieldVersions.AddRange(
                    NewVersion(dateVerId, null, dateDefId, CustomFieldValueType.Date),
                    NewVersion(dtVerId, null, dtDefId, CustomFieldValueType.DateTime)
                );

                for (var i = 0; i < 504; i++)
                {
                    Guid? tid = i < 2 ? null : (i % 2 == 0 ? tenantA : tenantB);
                    var legacyId = Guid.NewGuid();
                    var typedId = Guid.NewGuid();
                    migratedLegacyIds.Add(legacyId);
                    migratedTypedIds.Add(typedId);
                    allValueIds.Add(legacyId);
                    allValueIds.Add(typedId);

                    cfMig.CustomFieldValues.Add(
                        NewLegacyValue(
                            legacyId,
                            tid,
                            dateDefId,
                            entityTypeKey,
                            Guid.NewGuid(),
                            valueDate: expectedUtc
                        )
                    );
                    cfMig.EntityFieldValues.Add(
                        NewTypedValue(
                            typedId,
                            tid,
                            dateDefId,
                            dateVerId,
                            entityTypeKey,
                            Guid.NewGuid(),
                            valueDate: expectedUtc
                        )
                    );
                }

                cfMig.CustomFieldValues.Add(
                    NewLegacyValue(
                        dtControlLegacy,
                        tenantA,
                        dtDefId,
                        entityTypeKey,
                        Guid.NewGuid(),
                        valueDate: expectedUtc
                    )
                );
                cfMig.EntityFieldValues.Add(
                    NewTypedValue(
                        dtControlTyped,
                        tenantA,
                        dtDefId,
                        dtVerId,
                        entityTypeKey,
                        Guid.NewGuid(),
                        valueDate: expectedUtc
                    )
                );

                await cfMig.SaveChangesAsync();
            }

            var client = _hostFactory.ApiClient!;
            var session = await _hostFactory.EnsureAuthenticatedSuperAdminAsync();

            var run1 = await PostOpsAsync<MoveDateValuesToDateOnlyResult>(
                client,
                session.AccessToken,
                "/api/v1/custom-fields/ops/move-date-values"
            );
            run1.CustomFieldValueRowsMoved.Should().BeGreaterThanOrEqualTo(504);
            run1.EntityFieldValueRowsMoved.Should().BeGreaterThanOrEqualTo(504);
            run1.CustomFieldValueRowsFailed.Should().Be(0);
            run1.EntityFieldValueRowsFailed.Should().Be(0);

            var run2 = await PostOpsAsync<MoveDateValuesToDateOnlyResult>(
                client,
                session.AccessToken,
                "/api/v1/custom-fields/ops/move-date-values"
            );
            run2.CustomFieldValueRowsMoved.Should().Be(0);
            run2.EntityFieldValueRowsMoved.Should().Be(0);

            await using var verifyMig =
                _dbFixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>();
            var movedLegacyCount = await verifyMig
                .CustomFieldValues.IgnoreQueryFilters()
                .CountAsync(v =>
                    migratedLegacyIds.Contains(v.Id) && v.ValueDateOnly == expectedDay
                );
            var movedTypedCount = await verifyMig
                .EntityFieldValues.IgnoreQueryFilters()
                .CountAsync(v => migratedTypedIds.Contains(v.Id) && v.ValueDateOnly == expectedDay);
            movedLegacyCount.Should().Be(504);
            movedTypedCount.Should().Be(504);

            var touchedLegacyControl = await verifyMig
                .CustomFieldValues.IgnoreQueryFilters()
                .AnyAsync(v => v.Id == dtControlLegacy && v.ValueDateOnly != null);
            var touchedTypedControl = await verifyMig
                .EntityFieldValues.IgnoreQueryFilters()
                .AnyAsync(v => v.Id == dtControlTyped && v.ValueDateOnly != null);
            touchedLegacyControl.Should().BeFalse();
            touchedTypedControl.Should().BeFalse();
        }
        finally
        {
            await CleanupAsync(defIds, allValueIds);
        }
    }
}
