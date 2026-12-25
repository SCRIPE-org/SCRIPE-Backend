using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live zero-mock SQL Server Row-Level Security acceptance suite proving <c>SESSION_CONTEXT</c>
/// isolation via <c>SCHEMABINDING</c> inline TVFs, <c>BLOCK PREDICATE</c> write rejection
/// (error 33504), Tier B2 inherited-global read-only protection, and <c>ConnectionClosing</c>
/// connection-pool session reset under a least-privilege <c>scripe_app</c> user without
/// <c>ALTER ANY SECURITY POLICY</c>.
/// </summary>
[Collection(RlsSqlServerCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsSqlServerAcceptanceTests
{
    private readonly RlsSqlServerFixture _fixture;

    public RlsSqlServerAcceptanceTests(RlsSqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsSqlServerFact]
    public async Task SqlServer_SessionContextIsolation_BlockPredicateWriteRejection_And_ConnectionClosingPoolReset()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();
        var cfAId = Guid.NewGuid();
        var cfBId = Guid.NewGuid();
        var cfGlobalId = Guid.NewGuid();
        var cfPlatformOnlyId = Guid.NewGuid();

        var pooledAppConnStr = new SqlConnectionStringBuilder(_fixture.AppConnectionString)
        {
            Pooling = true,
            MaxPoolSize = 2,
            MinPoolSize = 1,
        }.ConnectionString;

        try
        {
            // ── 1. Seed CRM & CustomFields rows via privileged scripe_migrator ──
            await using (var crmMig = _fixture.CreateMigratorContext<SqlServerCRMDbContext>())
            {
                crmMig.Leads.AddRange(
                    new CrmLead
                    {
                        Id = leadAId,
                        TenantId = tenantA,
                        Title = $"SqlLead-A-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadBId,
                        TenantId = tenantB,
                        Title = $"SqlLead-B-{suffix}",
                        Currency = "SAR",
                    }
                );
                await crmMig.SaveChangesAsync();
            }

            await using (
                var cfMig = _fixture.CreateMigratorContext<SqlServerCustomFieldsDbContext>()
            )
            {
                cfMig.CustomFields.AddRange(
                    new CustomField
                    {
                        Id = cfAId,
                        TenantId = tenantA,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"sql_cf_a_{suffix}",
                        LabelEn = "SQL CF A",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = cfBId,
                        TenantId = tenantB,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"sql_cf_b_{suffix}",
                        LabelEn = "SQL CF B",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = cfGlobalId,
                        TenantId = null,
                        IsGloballyAvailable = true,
                        EntityTypeKey = "contacts.person",
                        Key = $"sql_cf_g_{suffix}",
                        LabelEn = "SQL CF Global",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = cfPlatformOnlyId,
                        TenantId = null,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"sql_cf_p_{suffix}",
                        LabelEn = "SQL CF PlatOnly",
                        ValueType = CustomFieldValueType.Text,
                    }
                );
                await cfMig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"sql-tenant-a-{suffix}")
                .ForTenant(tenantA);

            // ── 2. EF .IgnoreQueryFilters() read isolation under scripe_app ──
            await using (
                var crmApp = _fixture.CreateAppContext<SqlServerCRMDbContext>(
                    tenantAUser,
                    customConnectionString: pooledAppConnStr
                )
            )
            {
                var visibleLeads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => l.Id == leadAId || l.Id == leadBId)
                    .Select(l => l.Id)
                    .ToListAsync();
                visibleLeads.Should().Equal(leadAId);

                // EF SaveChanges write-guard forgery throws TenantIsolationViolationException
                crmApp.Leads.Add(
                    new CrmLead
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantB,
                        Title = "SqlForged",
                        Currency = "SAR",
                    }
                );
                await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                    crmApp.SaveChangesAsync()
                );
            }

            // ── 3. Tier B2 inherited-global read-only verification on SQL Server ──
            await using (
                var cfApp = _fixture.CreateAppContext<SqlServerCustomFieldsDbContext>(tenantAUser)
            )
            {
                var visibleCfs = await cfApp
                    .CustomFields.IgnoreQueryFilters()
                    .Where(c =>
                        c.Id == cfAId
                        || c.Id == cfBId
                        || c.Id == cfGlobalId
                        || c.Id == cfPlatformOnlyId
                    )
                    .Select(c => c.Id)
                    .ToListAsync();

                Assert.Equal(2, visibleCfs.Count);
                Assert.Contains(cfAId, visibleCfs);
                Assert.Contains(cfGlobalId, visibleCfs);
                Assert.DoesNotContain(cfBId, visibleCfs);
                Assert.DoesNotContain(cfPlatformOnlyId, visibleCfs);

                // Updating global row as Tenant A is rejected by SQL Server BEFORE UPDATE / AFTER UPDATE BLOCK PREDICATE (error 33504)
                var globalUpdEx = await Assert.ThrowsAsync<SqlException>(() =>
                    cfApp
                        .CustomFields.IgnoreQueryFilters()
                        .Where(c => c.Id == cfGlobalId)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.LabelEn, "SqlTampered"))
                );
                Assert.Equal(33504, globalUpdEx.Number);
            }

            // ── 4. ConnectionClosing pool-reset proof: fresh raw pooled connection has NULL SESSION_CONTEXT & sees 0 rows ──
            await using (var rawPooled = await _fixture.OpenAppConnectionAsync(pooledAppConnStr))
            {
                await using var ctxCheck = rawPooled.CreateCommand();
                ctxCheck.CommandText = """
                    SELECT
                        CONVERT(nvarchar(100), SESSION_CONTEXT(N'scripe_tenant_id')),
                        CONVERT(nvarchar(100), SESSION_CONTEXT(N'scripe_rls_bypass')),
                        (SELECT COUNT(*) FROM [crm].[crm_leads] WHERE Id IN (@a, @b));
                    """;
                ctxCheck.Parameters.AddWithValue("@a", leadAId);
                ctxCheck.Parameters.AddWithValue("@b", leadBId);

                await using var reader = await ctxCheck.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.True(
                    reader.IsDBNull(0),
                    "SESSION_CONTEXT('scripe_tenant_id') leaked across pooled connection!"
                );
                Assert.True(
                    reader.IsDBNull(1),
                    "SESSION_CONTEXT('scripe_rls_bypass') leaked across pooled connection!"
                );
                Assert.Equal(0, reader.GetInt32(2));
            }

            // ── 5. Raw SQL BLOCK PREDICATE rejection (SQL Server error 33504) for cross-tenant INSERT & re-parent UPDATE ──
            await using var rawApp = await _fixture.OpenAppConnectionAsync();
            try
            {
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    rawApp,
                    transaction: null,
                    DatabaseProvider.SqlServer,
                    new RlsSessionContextSnapshot(
                        tenantA,
                        tenantA,
                        [],
                        false,
                        RlsElevationReason.None
                    )
                );

                // 5a. Cross-tenant INSERT blocked by AFTER INSERT BLOCK PREDICATE (SqlException 33504)
                await using (var insCmd = rawApp.CreateCommand())
                {
                    insCmd.CommandText = """
                        INSERT INTO [crm].[crm_leads] (Id, TenantId, Title, Currency, Status, IsActive, IsDeleted, CreatedAt)
                        VALUES (@id, @tenantB, N'BlockPredicateForged', N'SAR', 0, 1, 0, SYSUTCDATETIME());
                        """;
                    insCmd.Parameters.AddWithValue("@id", Guid.NewGuid());
                    insCmd.Parameters.AddWithValue("@tenantB", tenantB);

                    var ex = await Assert.ThrowsAsync<SqlException>(() =>
                        insCmd.ExecuteNonQueryAsync()
                    );
                    Assert.Equal(33504, ex.Number);
                }

                // 5b. Re-parent UPDATE (TenantA -> TenantB) blocked by AFTER UPDATE BLOCK PREDICATE (SqlException 33504)
                await using (var reparentCmd = rawApp.CreateCommand())
                {
                    reparentCmd.CommandText =
                        "UPDATE [crm].[crm_leads] SET TenantId = @tenantB WHERE Id = @leadA;";
                    reparentCmd.Parameters.AddWithValue("@tenantB", tenantB);
                    reparentCmd.Parameters.AddWithValue("@leadA", leadAId);

                    var ex = await Assert.ThrowsAsync<SqlException>(() =>
                        reparentCmd.ExecuteNonQueryAsync()
                    );
                    Assert.Equal(33504, ex.Number);
                }

                // 5c. Foreign UPDATE / DELETE affects 0 rows
                await using (var updForeign = rawApp.CreateCommand())
                {
                    updForeign.CommandText =
                        "UPDATE [crm].[crm_leads] SET Title = N'Pwned' WHERE Id = @leadB;";
                    updForeign.Parameters.AddWithValue("@leadB", leadBId);
                    Assert.Equal(0, await updForeign.ExecuteNonQueryAsync());
                }
            }
            finally
            {
                await RlsProviderSqlAdapter.ClearContextAsync(rawApp, DatabaseProvider.SqlServer);
            }
        }
        finally
        {
            await using var migConn = await _fixture.OpenMigratorConnectionAsync();
            await using var cleanup = migConn.CreateCommand();
            cleanup.CommandText = """
                DELETE FROM [crm].[crm_leads] WHERE Id IN (@leadA, @leadB);
                DELETE FROM [customfields].[CustomFields] WHERE Id IN (@cfA, @cfB, @cfG, @cfP);
                """;
            cleanup.Parameters.AddWithValue("@leadA", leadAId);
            cleanup.Parameters.AddWithValue("@leadB", leadBId);
            cleanup.Parameters.AddWithValue("@cfA", cfAId);
            cleanup.Parameters.AddWithValue("@cfB", cfBId);
            cleanup.Parameters.AddWithValue("@cfG", cfGlobalId);
            cleanup.Parameters.AddWithValue("@cfP", cfPlatformOnlyId);
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
