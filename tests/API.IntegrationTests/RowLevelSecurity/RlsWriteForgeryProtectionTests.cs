using AstraFlow.Assertions;
using Communication.Infrastructure.Persistence;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live zero-mock PostgreSQL write-forgery protection suite verifying BOTH application-layer
/// <see cref="Core.Infrastructure.RowLevelSecurity.TenantWriteGuardInterceptor"/> and
/// database-layer PostgreSQL <c>WITH CHECK</c> / <c>USING</c> RLS policies (SQLSTATE <c>42501</c>
/// and 0-row isolation), including Tier B2 inherited-global read-only protection.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsWriteForgeryProtectionTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsWriteForgeryProtectionTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task EfSaveChanges_WriteGuard_BlocksCrossTenantInsert_ReparentUpdate_And_ForeignDelete()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();

        try
        {
            await using (var mig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
            {
                mig.Leads.AddRange(
                    new CrmLead
                    {
                        Id = leadAId,
                        TenantId = tenantA,
                        Title = $"Lead-A-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadBId,
                        TenantId = tenantB,
                        Title = $"Lead-B-{suffix}",
                        Currency = "SAR",
                    }
                );
                await mig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"forgery-ef-{suffix}")
                .ForTenant(tenantA);

            // 1. EF INSERT with foreign TenantId -> TenantIsolationViolationException
            await using (
                var appCtx = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(tenantAUser)
            )
            {
                appCtx.Leads.Add(
                    new CrmLead
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantB,
                        Title = "Forged-Insert",
                        Currency = "SAR",
                    }
                );
                await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                    appCtx.SaveChangesAsync()
                );
            }

            // 2. EF UPDATE re-parenting own row to Tenant B -> TenantIsolationViolationException
            await using (
                var appCtx = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(tenantAUser)
            )
            {
                var leadA = await appCtx.Leads.SingleAsync(l => l.Id == leadAId);
                leadA.TenantId = tenantB;
                await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                    appCtx.SaveChangesAsync()
                );
            }

            // 3. EF DELETE forged against Tenant B entity -> TenantIsolationViolationException
            await using (
                var appCtx = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(tenantAUser)
            )
            {
                var forgedStub = new CrmLead
                {
                    Id = leadBId,
                    TenantId = tenantB,
                    Title = $"Lead-B-{suffix}",
                    Currency = "SAR",
                };
                appCtx.Attach(forgedStub);
                appCtx.Leads.Remove(forgedStub);
                await Assert.ThrowsAsync<TenantIsolationViolationException>(() =>
                    appCtx.SaveChangesAsync()
                );
            }

            // Verify via scripe_migrator that Tenant B row is completely untouched.
            await using var verifyMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            var intactB = await verifyMig
                .Leads.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(l => l.Id == leadBId);
            intactB.TenantId.Should().Be(tenantB);
            intactB.Title.Should().Be($"Lead-B-{suffix}");
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM crm.crm_leads WHERE id IN (@a, @b);";
            cmd.Parameters.AddWithValue("a", leadAId);
            cmd.Parameters.AddWithValue("b", leadBId);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    [RlsPostgreSqlFact]
    public async Task RawSql_And_BulkExecuteUpdateDelete_RejectCrossTenantInsertAndReparentWith42501_AndAffectZeroForeignRows()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();
        var forgedId = Guid.NewGuid();

        try
        {
            await using (var mig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
            {
                mig.Leads.AddRange(
                    new CrmLead
                    {
                        Id = leadAId,
                        TenantId = tenantA,
                        Title = $"Orig-A-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadBId,
                        TenantId = tenantB,
                        Title = $"Orig-B-{suffix}",
                        Currency = "SAR",
                    }
                );
                await mig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"forgery-sql-{suffix}")
                .ForTenant(tenantA);

            // 1. EF ExecuteUpdateAsync re-parenting own row to Tenant B -> PostgreSQL 42501
            await using (
                var appCtx = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(tenantAUser)
            )
            {
                var pgEx = await Assert.ThrowsAsync<PostgresException>(() =>
                    appCtx
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == leadAId)
                        .ExecuteUpdateAsync(s => s.SetProperty(l => l.TenantId, tenantB))
                );
                pgEx.SqlState.Should().Be("42501");

                // 2. EF ExecuteUpdateAsync targeting Tenant B row -> affects 0 rows
                var updatedForeign = await appCtx
                    .Leads.IgnoreQueryFilters()
                    .Where(l => l.Id == leadBId)
                    .ExecuteUpdateAsync(s => s.SetProperty(l => l.Title, "PWNED"));
                updatedForeign.Should().Be(0);

                // 3. EF ExecuteDeleteAsync targeting Tenant B row -> affects 0 rows
                var deletedForeign = await appCtx
                    .Leads.IgnoreQueryFilters()
                    .Where(l => l.Id == leadBId)
                    .ExecuteDeleteAsync();
                deletedForeign.Should().Be(0);
            }

            // 4. Raw SQL INSERT into crm.crm_leads with Tenant B under Tenant A session -> PostgreSQL 42501
            await using var rawApp = await _fixture.OpenAppConnectionAsync();
            await using (var tx = await rawApp.BeginTransactionAsync())
            {
                await RlsPostgreSqlFixture.StampSessionAsync(
                    rawApp,
                    tx,
                    new RlsSessionContextSnapshot(
                        tenantA,
                        tenantA,
                        [],
                        false,
                        RlsElevationReason.None
                    )
                );

                await using var insertCmd = rawApp.CreateCommand();
                insertCmd.Transaction = tx;
                insertCmd.CommandText = """
                    INSERT INTO crm.crm_leads (id, tenant_id, title, currency, status, is_active, is_deleted, created_at)
                    VALUES (@id, @tenantB, 'Raw-Forged', 'SAR', 0, true, false, now());
                    """;
                insertCmd.Parameters.AddWithValue("id", forgedId);
                insertCmd.Parameters.AddWithValue("tenantB", tenantB);

                var insertEx = await Assert.ThrowsAsync<PostgresException>(() =>
                    insertCmd.ExecuteNonQueryAsync()
                );
                insertEx.SqlState.Should().Be("42501");
                await tx.RollbackAsync();
            }

            // 5. Raw SQL UPDATE / DELETE targeting Tenant B under Tenant A session -> 0 rows affected
            await using (var tx = await rawApp.BeginTransactionAsync())
            {
                await RlsPostgreSqlFixture.StampSessionAsync(
                    rawApp,
                    tx,
                    new RlsSessionContextSnapshot(
                        tenantA,
                        tenantA,
                        [],
                        false,
                        RlsElevationReason.None
                    )
                );

                await using var updCmd = rawApp.CreateCommand();
                updCmd.Transaction = tx;
                updCmd.CommandText = "UPDATE crm.crm_leads SET title = 'Raw-Pwned' WHERE id = @id;";
                updCmd.Parameters.AddWithValue("id", leadBId);
                var updRows = await updCmd.ExecuteNonQueryAsync();
                updRows.Should().Be(0);

                await using var delCmd = rawApp.CreateCommand();
                delCmd.Transaction = tx;
                delCmd.CommandText = "DELETE FROM crm.crm_leads WHERE id = @id;";
                delCmd.Parameters.AddWithValue("id", leadBId);
                var delRows = await delCmd.ExecuteNonQueryAsync();
                delRows.Should().Be(0);

                await tx.CommitAsync();
            }

            // 6. Verify Tenant B row intact via scripe_migrator
            await using var verifyMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            var rowB = await verifyMig
                .Leads.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(l => l.Id == leadBId);
            rowB.Title.Should().Be($"Orig-B-{suffix}");
            rowB.TenantId.Should().Be(tenantB);
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM crm.crm_leads WHERE id IN (@a, @b, @f);";
            cmd.Parameters.AddWithValue("a", leadAId);
            cmd.Parameters.AddWithValue("b", leadBId);
            cmd.Parameters.AddWithValue("f", forgedId);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    [RlsPostgreSqlFact]
    public async Task TierB2_GlobalRows_AreReadableByTenants_ButBlockedFromTenantInsertUpdateAndDelete()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var cfGlobalId = Guid.NewGuid();
        var tmplGlobalId = Guid.NewGuid();
        var roleGlobalId = Guid.NewGuid();

        try
        {
            // Seed global (TenantId = NULL) Tier B2 rows via scripe_migrator
            await using (
                var cfMig = _fixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>()
            )
            {
                cfMig.CustomFields.Add(
                    new CustomField
                    {
                        Id = cfGlobalId,
                        TenantId = null,
                        IsGloballyAvailable = true,
                        EntityTypeKey = "contacts.person",
                        Key = $"global_cf_{suffix}",
                        LabelEn = $"Global CF {suffix}",
                        ValueType = CustomFieldValueType.Text,
                    }
                );
                await cfMig.SaveChangesAsync();
            }

            await using (
                var commMig = _fixture.CreateMigratorContext<PostgreSqlCommunicationDbContext>()
            )
            {
                commMig.MessageTemplates.Add(
                    new MessageTemplate
                    {
                        Id = tmplGlobalId,
                        TenantId = null,
                        Key = $"global_tmpl_{suffix}",
                        Channel = MessageChannel.Email,
                        Subject = "Global Subject",
                        Body = "Hello {{ name }}",
                        Language = "en",
                    }
                );
                await commMig.SaveChangesAsync();
            }

            await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
            {
                idMig.Tenants.Add(
                    new Tenant
                    {
                        Id = tenantA,
                        Name = $"B2TenantA-{suffix}",
                        Code = $"b2-{suffix}",
                    }
                );
                idMig.Roles.Add(
                    new Role
                    {
                        Id = roleGlobalId,
                        TenantId = null,
                        NameEn = $"Global Role {suffix}",
                        NameAr = $"دور عام {suffix}",
                        Code = $"GLOBAL_ROLE_{suffix}",
                        IsSystem = true,
                    }
                );
                await idMig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"tier-b2-tenant-{suffix}")
                .ForTenant(tenantA);

            // 1. CustomField: Tenant A CAN read global row, CANNOT update/delete it, CANNOT insert TenantId=NULL
            await using (
                var cfApp = _fixture.CreateAppContext<PostgreSqlCustomFieldsDbContext>(tenantAUser)
            )
            {
                var readGlobal = await cfApp
                    .CustomFields.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(c => c.Id == cfGlobalId);
                Assert.NotNull(readGlobal);

                var updCount = await cfApp
                    .CustomFields.IgnoreQueryFilters()
                    .Where(c => c.Id == cfGlobalId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.LabelEn, "Tampered"));
                updCount.Should().Be(0);

                var delCount = await cfApp
                    .CustomFields.IgnoreQueryFilters()
                    .Where(c => c.Id == cfGlobalId)
                    .ExecuteDeleteAsync();
                delCount.Should().Be(0);
            }

            // 2. MessageTemplate: Tenant A CAN read global row, CANNOT update/delete it
            await using (
                var commApp = _fixture.CreateAppContext<PostgreSqlCommunicationDbContext>(
                    tenantAUser
                )
            )
            {
                var readTmpl = await commApp
                    .MessageTemplates.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(t => t.Id == tmplGlobalId);
                Assert.NotNull(readTmpl);

                var updCount = await commApp
                    .MessageTemplates.IgnoreQueryFilters()
                    .Where(t => t.Id == tmplGlobalId)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.Subject, "Tampered"));
                updCount.Should().Be(0);

                var delCount = await commApp
                    .MessageTemplates.IgnoreQueryFilters()
                    .Where(t => t.Id == tmplGlobalId)
                    .ExecuteDeleteAsync();
                delCount.Should().Be(0);
            }

            // 3. Role: Tenant A CAN read global row, CANNOT update/delete it
            await using (
                var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(tenantAUser)
            )
            {
                var readRole = await idApp
                    .Roles.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(r => r.Id == roleGlobalId);
                Assert.NotNull(readRole);

                var updCount = await idApp
                    .Roles.IgnoreQueryFilters()
                    .Where(r => r.Id == roleGlobalId)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.NameEn, "Tampered"));
                updCount.Should().Be(0);

                var delCount = await idApp
                    .Roles.IgnoreQueryFilters()
                    .Where(r => r.Id == roleGlobalId)
                    .ExecuteDeleteAsync();
                delCount.Should().Be(0);
            }

            // 4. Raw SQL INSERT with tenant_id = NULL into all 3 Tier B2 tables under Tenant A -> 42501!
            await using var rawApp = await _fixture.OpenAppConnectionAsync();

            var nullInsertStatements = new[]
            {
                $"INSERT INTO customfields.custom_fields (id, tenant_id, is_globally_available, entity_type_key, key, label_en, value_type, is_required, is_active, is_deleted, created_at) VALUES ('{Guid.NewGuid()}', NULL, true, 'contacts.person', 'forged_cf_{suffix}', 'Forged', 0, false, true, false, now());",
                $"INSERT INTO communication.message_templates (id, tenant_id, key, channel, body, language, is_active, version, usage_count, is_deleted, created_at) VALUES ('{Guid.NewGuid()}', NULL, 'forged_tmpl_{suffix}', 0, 'Body', 'en', true, 1, 0, false, now());",
                $"INSERT INTO identity.roles (id, tenant_id, name_en, name_ar, code, is_system, is_deletable, is_permission_locked, is_tenant_super_admin, is_default_role, priority, is_landing_enforced, is_active, is_deleted, created_at) VALUES ('{Guid.NewGuid()}', NULL, 'Forged', 'مزور', 'FORGED_{suffix}', false, true, false, false, false, 10, false, true, false, now());",
            };

            foreach (var sql in nullInsertStatements)
            {
                await using var tx = await rawApp.BeginTransactionAsync();
                await RlsPostgreSqlFixture.StampSessionAsync(
                    rawApp,
                    tx,
                    new RlsSessionContextSnapshot(
                        tenantA,
                        tenantA,
                        [],
                        false,
                        RlsElevationReason.None
                    )
                );

                await using var cmd = rawApp.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = sql;
                var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                    cmd.ExecuteNonQueryAsync()
                );
                ex.SqlState.Should().Be("42501");
                await tx.RollbackAsync();
            }
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM customfields.custom_fields WHERE id = @cf;
                DELETE FROM communication.message_templates WHERE id = @tmpl;
                DELETE FROM identity.roles WHERE id = @role;
                DELETE FROM identity.tenants WHERE id = @tA;
                """;
            cmd.Parameters.AddWithValue("cf", cfGlobalId);
            cmd.Parameters.AddWithValue("tmpl", tmplGlobalId);
            cmd.Parameters.AddWithValue("role", roleGlobalId);
            cmd.Parameters.AddWithValue("tA", tenantA);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
