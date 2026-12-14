using System.Text.Json;
using System.Text.Json.Serialization;
using AstraFlow.Assertions;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Proves CustomFields operator handlers enforce <see cref="Core.Domain.RowLevelSecurity.RlsElevationReason.PlatformCrossTenant"/>
/// explicitly under live PostgreSQL 18.6 <c>scripe_app</c> + <c>Enforce</c> RLS so tenant-owned
/// definitions, values, and twins are never silently truncated during cross-tenant operations.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed partial class RlsCustomFieldsOpsAcceptanceTests
    : IClassFixture<RlsDualRoleHttpWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly RlsPostgreSqlFixture _dbFixture;
    private readonly RlsDualRoleHttpWebApplicationFactory _hostFactory;

    public RlsCustomFieldsOpsAcceptanceTests(
        RlsPostgreSqlFixture dbFixture,
        RlsDualRoleHttpWebApplicationFactory hostFactory
    )
    {
        _dbFixture = dbFixture;
        _hostFactory = hostFactory;
    }

    [RlsPostgreSqlFact]
    public async Task BackfillAndReconcile_AsPlatformSuperAdmin_IncludesTwoTenantsAndPlatformRows()
    {
        const string entityTypeKey = "crm.lead";
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var ownerA = Guid.NewGuid();
        var ownerB = Guid.NewGuid();
        var ownerPlat = Guid.NewGuid();

        var defA = Guid.NewGuid();
        var verA = Guid.NewGuid();
        var defNoTwinA = Guid.NewGuid();
        var defB = Guid.NewGuid();
        var verB = Guid.NewGuid();
        var defPlat = Guid.NewGuid();
        var verPlat = Guid.NewGuid();

        var valA = Guid.NewGuid();
        var valNoTwinA = Guid.NewGuid();
        var valB = Guid.NewGuid();
        var valPlat = Guid.NewGuid();
        var defIds = new[] { defA, defNoTwinA, defB, defPlat };
        var valIds = new[] { valA, valNoTwinA, valB, valPlat };

        try
        {
            await using (
                var cfMig = _dbFixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>()
            )
            {
                cfMig.CustomFields.AddRange(
                    NewField(
                        defA,
                        tenantA,
                        false,
                        entityTypeKey,
                        $"a_txt_{suffix}",
                        CustomFieldValueType.Text
                    ),
                    NewField(
                        defNoTwinA,
                        tenantA,
                        false,
                        entityTypeKey,
                        $"a_untwin_{suffix}",
                        CustomFieldValueType.Text
                    ),
                    NewField(
                        defB,
                        tenantB,
                        false,
                        entityTypeKey,
                        $"b_txt_{suffix}",
                        CustomFieldValueType.Text
                    ),
                    NewField(
                        defPlat,
                        null,
                        true,
                        entityTypeKey,
                        $"p_txt_{suffix}",
                        CustomFieldValueType.Text
                    )
                );
                cfMig.FieldDefinitions.AddRange(
                    NewDefinition(defA, tenantA, entityTypeKey, $"a_txt_{suffix}"),
                    NewDefinition(defB, tenantB, entityTypeKey, $"b_txt_{suffix}"),
                    NewDefinition(defPlat, null, entityTypeKey, $"p_txt_{suffix}")
                );
                cfMig.FieldVersions.AddRange(
                    NewVersion(verA, tenantA, defA, CustomFieldValueType.Text),
                    NewVersion(verB, tenantB, defB, CustomFieldValueType.Text),
                    NewVersion(verPlat, null, defPlat, CustomFieldValueType.Text)
                );
                cfMig.CustomFieldValues.AddRange(
                    NewLegacyValue(valA, tenantA, defA, entityTypeKey, ownerA, valueText: "alpha"),
                    NewLegacyValue(
                        valNoTwinA,
                        tenantA,
                        defNoTwinA,
                        entityTypeKey,
                        ownerA,
                        valueText: "untwinned"
                    ),
                    NewLegacyValue(valB, tenantB, defB, entityTypeKey, ownerB, valueText: "beta"),
                    NewLegacyValue(
                        valPlat,
                        null,
                        defPlat,
                        entityTypeKey,
                        ownerPlat,
                        valueText: "plat"
                    )
                );
                await cfMig.SaveChangesAsync();
            }

            var client = _hostFactory.ApiClient!;
            var session = await _hostFactory.EnsureAuthenticatedSuperAdminAsync();

            var run1 = await PostOpsAsync<BackfillEntityFieldValuesResult>(
                client,
                session.AccessToken,
                "/api/v1/custom-fields/ops/backfill-values"
            );
            run1.ValuesCreated.Should().BeGreaterThanOrEqualTo(3);
            run1.ValuesSkippedNoDefinitionTwin.Should().BeGreaterThanOrEqualTo(1);
            run1.ValuesFailed.Should().Be(0);

            var run2 = await PostOpsAsync<BackfillEntityFieldValuesResult>(
                client,
                session.AccessToken,
                "/api/v1/custom-fields/ops/backfill-values"
            );
            run2.ValuesCreated.Should().Be(0);

            var scoped = await GetOpsAsync<ReconciliationReport>(
                client,
                session.AccessToken,
                $"/api/v1/custom-fields/ops/reconcile-values?entityTypeKey={entityTypeKey}&tenantId={tenantA}"
            );
            scoped.Verdict.Should().Be(DropReadinessVerdict.Blocked);
            scoped.SourceValuesExcludedNoDefinitionTwin.Should().BeGreaterThanOrEqualTo(1);
            scoped.FilteredSourceValueCount.Should().BeGreaterThanOrEqualTo(2);
            scoped.TargetValueCount.Should().Be(scoped.FilteredSourceValueCount);
            scoped.RowSetParity.Should().BeTrue();

            var unscoped = await GetOpsAsync<ReconciliationReport>(
                client,
                session.AccessToken,
                $"/api/v1/custom-fields/ops/reconcile-values?entityTypeKey={entityTypeKey}"
            );
            unscoped.Verdict.Should().Be(DropReadinessVerdict.NotAssessable);
            unscoped.FilteredSourceValueCount.Should().BeGreaterThanOrEqualTo(3);
            unscoped.TargetValueCount.Should().Be(unscoped.FilteredSourceValueCount);

            await using var verifyMig =
                _dbFixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>();
            var persistedTargets = await verifyMig
                .EntityFieldValues.IgnoreQueryFilters()
                .Where(v => valIds.Contains(v.Id))
                .Select(v => new { v.Id, v.TenantId })
                .ToListAsync();
            persistedTargets
                .Select(v => v.Id)
                .Should()
                .BeEquivalentTo(new[] { valA, valB, valPlat }, o => o.IgnoringCollectionOrder());
            persistedTargets.Single(v => v.Id == valA).TenantId.Should().Be(tenantA);
            persistedTargets.Single(v => v.Id == valB).TenantId.Should().Be(tenantB);
            persistedTargets.Single(v => v.Id == valPlat).TenantId.Should().BeNull();
        }
        finally
        {
            await CleanupAsync(defIds, valIds);
        }
    }
}
