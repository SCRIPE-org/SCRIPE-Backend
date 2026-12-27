using AstraFlow.Assertions;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Infrastructure.Persistence;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live zero-mock PostgreSQL proof that <c>.IgnoreQueryFilters()</c>, <c>FromSqlRaw</c>,
/// and raw <see cref="NpgsqlCommand"/> queries executed as <c>scripe_app</c>
/// (<c>NOSUPERUSER NOBYPASSRLS</c>) cannot read cross-tenant rows, fail closed when session
/// context is unset, and remain enforced even on table owners via <c>FORCE ROW LEVEL SECURITY</c>.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsIgnoreQueryFiltersBypassProofTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsIgnoreQueryFiltersBypassProofTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task IgnoreQueryFilters_FromSqlRaw_And_RawNpgsql_NeverLeakForeignTenantRows_And_FailClosedWhenUnset()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();
        var invoiceAId = Guid.NewGuid();
        var invoiceBId = Guid.NewGuid();
        var customerAccountAId = Guid.NewGuid();
        var customerAccountBId = Guid.NewGuid();
        var userAId = Guid.NewGuid();
        var userBId = Guid.NewGuid();
        var userPlatformId = Guid.NewGuid();
        var customFieldAId = Guid.NewGuid();
        var customFieldBId = Guid.NewGuid();
        var customFieldGlobalId = Guid.NewGuid();
        var customFieldPlatformOnlyId = Guid.NewGuid();
        var apiKeyAId = Guid.NewGuid();
        var apiKeyBId = Guid.NewGuid();
        var resourceAId = Guid.NewGuid();
        var resourceBId = Guid.NewGuid();
        var reservationAId = Guid.NewGuid();
        var reservationBId = Guid.NewGuid();
        var regProfileId = Guid.NewGuid();
        var dsrAId = Guid.NewGuid();
        var dsrBId = Guid.NewGuid();
        var dsrPlatformId = Guid.NewGuid();

        try
        {
            // ── 1. Seed Tenant A, Tenant B, and Platform rows using scripe_migrator ──
            await using (var crmMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
            {
                crmMig.Leads.AddRange(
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
                await crmMig.SaveChangesAsync();
            }

            await using (
                var entMig = _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>()
            )
            {
                entMig.Invoices.AddRange(
                    new Invoice
                    {
                        Id = invoiceAId,
                        TenantId = tenantA,
                        InvoiceNumber = $"INV-A-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 100m,
                        Total = 100m,
                    },
                    new Invoice
                    {
                        Id = invoiceBId,
                        TenantId = tenantB,
                        InvoiceNumber = $"INV-B-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 200m,
                        Total = 200m,
                    }
                );
                await entMig.SaveChangesAsync();
            }

            await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
            {
                idMig.Tenants.AddRange(
                    new Tenant
                    {
                        Id = tenantA,
                        Name = $"TenantA-{suffix}",
                        Code = $"ta-{suffix}",
                    },
                    new Tenant
                    {
                        Id = tenantB,
                        Name = $"TenantB-{suffix}",
                        Code = $"tb-{suffix}",
                    }
                );
                idMig.CustomerAccounts.AddRange(
                    new CustomerAccount
                    {
                        Id = customerAccountAId,
                        TenantId = tenantA,
                        Username = $"user-a-{suffix}",
                        PasswordHash = "hash-a",
                    },
                    new CustomerAccount
                    {
                        Id = customerAccountBId,
                        TenantId = tenantB,
                        Username = $"user-b-{suffix}",
                        PasswordHash = "hash-b",
                    }
                );
                idMig.Users.AddRange(
                    new global::Identity.Domain.Entities.User
                    {
                        Id = userAId,
                        TenantId = tenantA,
                        Username = $"user-a-{suffix}",
                        Email = $"user-a-{suffix}@rls.test",
                        PasswordHash = "hash-a",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = userBId,
                        TenantId = tenantB,
                        Username = $"user-b-{suffix}",
                        Email = $"user-b-{suffix}@rls.test",
                        PasswordHash = "hash-b",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = userPlatformId,
                        TenantId = null,
                        Username = $"user-plat-{suffix}",
                        Email = $"user-plat-{suffix}@rls.test",
                        PasswordHash = "hash-p",
                        IsSuperUser = true,
                    }
                );
                await idMig.SaveChangesAsync();
            }

            await using (
                var cfMig = _fixture.CreateMigratorContext<PostgreSqlCustomFieldsDbContext>()
            )
            {
                cfMig.CustomFields.AddRange(
                    new CustomField
                    {
                        Id = customFieldAId,
                        TenantId = tenantA,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"cf_a_{suffix}",
                        LabelEn = "CF A",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = customFieldBId,
                        TenantId = tenantB,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"cf_b_{suffix}",
                        LabelEn = "CF B",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = customFieldGlobalId,
                        TenantId = null,
                        IsGloballyAvailable = true,
                        EntityTypeKey = "contacts.person",
                        Key = $"cf_global_{suffix}",
                        LabelEn = "CF Global",
                        ValueType = CustomFieldValueType.Text,
                    },
                    new CustomField
                    {
                        Id = customFieldPlatformOnlyId,
                        TenantId = null,
                        IsGloballyAvailable = false,
                        EntityTypeKey = "contacts.person",
                        Key = $"cf_plat_{suffix}",
                        LabelEn = "CF Platform Only",
                        ValueType = CustomFieldValueType.Text,
                    }
                );
                await cfMig.SaveChangesAsync();
            }

            await using (
                var intMig = _fixture.CreateMigratorContext<PostgreSqlIntegrationsDbContext>()
            )
            {
                intMig.ApiKeys.AddRange(
                    new ApiKey
                    {
                        Id = apiKeyAId,
                        TenantId = tenantA,
                        Name = $"KeyA-{suffix}",
                        Prefix = "pk_a",
                        KeyHash = $"hash_a_{suffix}",
                        Scopes = "read",
                    },
                    new ApiKey
                    {
                        Id = apiKeyBId,
                        TenantId = tenantB,
                        Name = $"KeyB-{suffix}",
                        Prefix = "pk_b",
                        KeyHash = $"hash_b_{suffix}",
                        Scopes = "read",
                    }
                );
                await intMig.SaveChangesAsync();
            }

            await using (var venueMig = _fixture.CreateMigratorContext<PostgreSqlVenueDbContext>())
            {
                var start = DateTime.UtcNow.AddDays(1);
                venueMig
                    .Set<SchedulableResource>()
                    .AddRange(
                        new SchedulableResource
                        {
                            Id = resourceAId,
                            TenantId = tenantA,
                            FacilityResourceProfileId = Guid.NewGuid(),
                            Name = $"Court-A-{suffix}",
                        },
                        new SchedulableResource
                        {
                            Id = resourceBId,
                            TenantId = tenantB,
                            FacilityResourceProfileId = Guid.NewGuid(),
                            Name = $"Court-B-{suffix}",
                        }
                    );
                venueMig
                    .Set<Reservation>()
                    .AddRange(
                        new Reservation
                        {
                            Id = reservationAId,
                            TenantId = tenantA,
                            ReservationNumber = $"RES-A-{suffix}",
                            ResourceId = resourceAId,
                            RequestedStartUtc = start,
                            RequestedEndUtc = start.AddHours(1),
                            CustomerContactId = Guid.NewGuid(),
                            BookerContactId = Guid.NewGuid(),
                            PayerContactId = Guid.NewGuid(),
                        },
                        new Reservation
                        {
                            Id = reservationBId,
                            TenantId = tenantB,
                            ReservationNumber = $"RES-B-{suffix}",
                            ResourceId = resourceBId,
                            RequestedStartUtc = start,
                            RequestedEndUtc = start.AddHours(1),
                            CustomerContactId = Guid.NewGuid(),
                            BookerContactId = Guid.NewGuid(),
                            PayerContactId = Guid.NewGuid(),
                        }
                    );
                await venueMig.SaveChangesAsync();
            }

            await using (
                var compMig = _fixture.CreateMigratorContext<PostgreSqlComplianceDbContext>()
            )
            {
                compMig.RegulationProfiles.Add(
                    new RegulationProfile
                    {
                        Id = regProfileId,
                        Code = $"R{suffix[..6]}",
                        Name = $"Reg-{suffix}",
                    }
                );
                compMig.DataSubjectRequests.AddRange(
                    new DataSubjectRequest
                    {
                        Id = dsrAId,
                        TenantId = tenantA,
                        SubjectType = SubjectType.CustomerAccount,
                        SubjectId = customerAccountAId,
                        SubjectEmail = $"dsr-a-{suffix}@rls.test",
                        RequestType = DsrRequestType.Export,
                        RegulationProfileId = regProfileId,
                        Deadline = DateTime.UtcNow.AddDays(30),
                    },
                    new DataSubjectRequest
                    {
                        Id = dsrBId,
                        TenantId = tenantB,
                        SubjectType = SubjectType.CustomerAccount,
                        SubjectId = customerAccountBId,
                        SubjectEmail = $"dsr-b-{suffix}@rls.test",
                        RequestType = DsrRequestType.Export,
                        RegulationProfileId = regProfileId,
                        Deadline = DateTime.UtcNow.AddDays(30),
                    },
                    new DataSubjectRequest
                    {
                        Id = dsrPlatformId,
                        TenantId = null,
                        SubjectType = SubjectType.User,
                        SubjectId = userPlatformId,
                        SubjectEmail = $"dsr-p-{suffix}@rls.test",
                        RequestType = DsrRequestType.Export,
                        RegulationProfileId = regProfileId,
                        Deadline = DateTime.UtcNow.AddDays(30),
                    }
                );
                await compMig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"tenant-a-attacker-{suffix}")
                .ForTenant(tenantA);

            // ── 2. Attack via .IgnoreQueryFilters() across all 8 Tier A / B1 / B2 tables ──
            await using (
                var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(tenantAUser)
            )
            {
                var leads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => l.Id == leadAId || l.Id == leadBId)
                    .Select(l => l.Id)
                    .ToListAsync();
                leads.Should().Equal(leadAId);

                // Attack via FromSqlRaw on PostgreSQL scripe_app
                var rawLeadIds = await crmApp
                    .Leads.FromSqlRaw(
                        "SELECT * FROM crm.crm_leads WHERE id IN ({0}, {1})",
                        leadAId,
                        leadBId
                    )
                    .IgnoreQueryFilters()
                    .Select(l => l.Id)
                    .ToListAsync();
                rawLeadIds.Should().Equal(leadAId);
            }

            await using (
                var entApp = _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(tenantAUser)
            )
            {
                var invoices = await entApp
                    .Invoices.IgnoreQueryFilters()
                    .Where(i => i.Id == invoiceAId || i.Id == invoiceBId)
                    .Select(i => i.Id)
                    .ToListAsync();
                invoices.Should().Equal(invoiceAId);
            }

            await using (
                var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(tenantAUser)
            )
            {
                var customerAccounts = await idApp
                    .CustomerAccounts.IgnoreQueryFilters()
                    .Where(u => u.Id == customerAccountAId || u.Id == customerAccountBId)
                    .Select(u => u.Id)
                    .ToListAsync();
                customerAccounts.Should().Equal(customerAccountAId);

                var users = await idApp
                    .Users.IgnoreQueryFilters()
                    .Where(a => a.Id == userAId || a.Id == userBId || a.Id == userPlatformId)
                    .Select(a => a.Id)
                    .ToListAsync();
                users.Should().Equal(userAId);
            }

            await using (
                var cfApp = _fixture.CreateAppContext<PostgreSqlCustomFieldsDbContext>(tenantAUser)
            )
            {
                var cfIds = await cfApp
                    .CustomFields.IgnoreQueryFilters()
                    .Where(cf =>
                        cf.Id == customFieldAId
                        || cf.Id == customFieldBId
                        || cf.Id == customFieldGlobalId
                        || cf.Id == customFieldPlatformOnlyId
                    )
                    .Select(cf => cf.Id)
                    .ToListAsync();

                // Tenant A sees own row + IsGloballyAvailable=true row, NEVER Tenant B or PlatformOnly!
                Assert.Equal(2, cfIds.Count);
                Assert.Contains(customFieldAId, cfIds);
                Assert.Contains(customFieldGlobalId, cfIds);
                Assert.DoesNotContain(customFieldBId, cfIds);
                Assert.DoesNotContain(customFieldPlatformOnlyId, cfIds);
            }

            await using (
                var intApp = _fixture.CreateAppContext<PostgreSqlIntegrationsDbContext>(tenantAUser)
            )
            {
                var keys = await intApp
                    .ApiKeys.IgnoreQueryFilters()
                    .Where(k => k.Id == apiKeyAId || k.Id == apiKeyBId)
                    .Select(k => k.Id)
                    .ToListAsync();
                keys.Should().Equal(apiKeyAId);
            }

            await using (
                var venueApp = _fixture.CreateAppContext<PostgreSqlVenueDbContext>(tenantAUser)
            )
            {
                var reservations = await venueApp
                    .Set<Reservation>()
                    .IgnoreQueryFilters()
                    .Where(r => r.Id == reservationAId || r.Id == reservationBId)
                    .Select(r => r.Id)
                    .ToListAsync();
                reservations.Should().Equal(reservationAId);
            }

            await using (
                var compApp = _fixture.CreateAppContext<PostgreSqlComplianceDbContext>(tenantAUser)
            )
            {
                var dsrs = await compApp
                    .DataSubjectRequests.IgnoreQueryFilters()
                    .Where(d => d.Id == dsrAId || d.Id == dsrBId || d.Id == dsrPlatformId)
                    .Select(d => d.Id)
                    .ToListAsync();
                dsrs.Should().Equal(dsrAId);
            }

            // ── 3. Attack via raw NpgsqlCommand with Tenant A stamped vs unset (fail-closed) ──
            await using var rawAppConn = await _fixture.OpenAppConnectionAsync();

            var targetedTables = new (
                string QualifiedTable,
                Guid RowA,
                Guid RowB,
                Guid? RowPlatform
            )[]
            {
                ("crm.crm_leads", leadAId, leadBId, null),
                ("entitlements.invoices", invoiceAId, invoiceBId, null),
                ("identity.customer_accounts", customerAccountAId, customerAccountBId, null),
                ("identity.users", userAId, userBId, userPlatformId),
                (
                    "customfields.custom_fields",
                    customFieldAId,
                    customFieldBId,
                    customFieldPlatformOnlyId
                ),
                ("integrations.api_keys", apiKeyAId, apiKeyBId, null),
                ("venue.reservations", reservationAId, reservationBId, null),
                ("compliance.data_subject_requests", dsrAId, dsrBId, dsrPlatformId),
            };

            // 3a. Raw NpgsqlCommand scoped to Tenant A sees ONLY Tenant A row (0 foreign rows).
            await using (var tx = await rawAppConn.BeginTransactionAsync())
            {
                await RlsPostgreSqlFixture.StampSessionAsync(
                    rawAppConn,
                    tx,
                    new RlsSessionContextSnapshot(
                        tenantA,
                        tenantA,
                        [],
                        false,
                        Core.Domain.RowLevelSecurity.RlsElevationReason.None
                    )
                );

                foreach (var (table, rowA, rowB, rowPlat) in targetedTables)
                {
                    await using var cmd = rawAppConn.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = $"SELECT count(*) FROM {table} WHERE id = @rowB;";
                    cmd.Parameters.AddWithValue("rowB", rowB);
                    var foreignCount = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                    Assert.Equal(0L, foreignCount);

                    if (rowPlat.HasValue)
                    {
                        await using var platCmd = rawAppConn.CreateCommand();
                        platCmd.Transaction = tx;
                        platCmd.CommandText = $"SELECT count(*) FROM {table} WHERE id = @rowPlat;";
                        platCmd.Parameters.AddWithValue("rowPlat", rowPlat.Value);
                        var platCount = Convert.ToInt64(await platCmd.ExecuteScalarAsync());
                        Assert.Equal(0L, platCount);
                    }

                    await using var ownCmd = rawAppConn.CreateCommand();
                    ownCmd.Transaction = tx;
                    ownCmd.CommandText = $"SELECT count(*) FROM {table} WHERE id = @rowA;";
                    ownCmd.Parameters.AddWithValue("rowA", rowA);
                    var ownCount = Convert.ToInt64(await ownCmd.ExecuteScalarAsync());
                    Assert.Equal(1L, ownCount);
                }

                await tx.CommitAsync();
            }

            // 3b. Raw NpgsqlCommand with NO session GUCs set MUST fail closed (0 rows on all 8 tables!).
            foreach (var (table, rowA, rowB, rowPlat) in targetedTables)
            {
                await using var cmd = rawAppConn.CreateCommand();
                cmd.CommandText =
                    $"SELECT count(*) FROM {table} WHERE id IN (@rowA, @rowB"
                    + (rowPlat.HasValue ? ", @rowPlat" : string.Empty)
                    + ");";
                cmd.Parameters.AddWithValue("rowA", rowA);
                cmd.Parameters.AddWithValue("rowB", rowB);
                if (rowPlat.HasValue)
                {
                    cmd.Parameters.AddWithValue("rowPlat", rowPlat.Value);
                }

                var unsetVisibleCount = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                Assert.Equal(0L, unsetVisibleCount);
            }
        }
        finally
        {
            await CleanupSeededRowsAsync(
                leadAId,
                leadBId,
                invoiceAId,
                invoiceBId,
                customerAccountAId,
                customerAccountBId,
                userAId,
                userBId,
                userPlatformId,
                tenantA,
                tenantB,
                customFieldAId,
                customFieldBId,
                customFieldGlobalId,
                customFieldPlatformOnlyId,
                apiKeyAId,
                apiKeyBId,
                reservationAId,
                reservationBId,
                resourceAId,
                resourceBId,
                dsrAId,
                dsrBId,
                dsrPlatformId,
                regProfileId
            );
        }
    }

    [RlsPostgreSqlFact]
    public async Task ForceRowLevelSecurity_IsEnabledOnAllProtectedTables_AndEnforcedEvenOnTableOwnerWithoutBypassRls()
    {
        // 1. Verify pg_class.relrowsecurity = true AND relforcerowsecurity = true on key protected tables.
        await using var migConn = await _fixture.OpenMigratorConnectionAsync();
        var protectedTables = new[]
        {
            ("crm", "crm_leads"),
            ("entitlements", "invoices"),
            ("identity", "customer_accounts"),
            ("identity", "users"),
            ("customfields", "custom_fields"),
            ("integrations", "api_keys"),
            ("venue", "reservations"),
            ("compliance", "data_subject_requests"),
        };

        foreach (var (schema, table) in protectedTables)
        {
            await using var checkCmd = migConn.CreateCommand();
            checkCmd.CommandText = """
                SELECT c.relrowsecurity, c.relforcerowsecurity
                FROM pg_catalog.pg_class c
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = @schema AND c.relname = @table;
                """;
            checkCmd.Parameters.AddWithValue("schema", schema);
            checkCmd.Parameters.AddWithValue("table", table);

            await using var reader = await checkCmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync(), $"Expected table {schema}.{table} to exist.");
            Assert.True(reader.GetBoolean(0), $"relrowsecurity must be true on {schema}.{table}.");
            Assert.True(
                reader.GetBoolean(1),
                $"relforcerowsecurity must be true on {schema}.{table}."
            );
        }

        // 2. Live proof: scripe_app (NOSUPERUSER NOBYPASSRLS) creates and OWNS a table with
        //    ENABLE + FORCE ROW LEVEL SECURITY and is STILL fenced by its own RLS policy!
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await using var appConn = await _fixture.OpenAppConnectionAsync();

        await using (var setupCmd = appConn.CreateCommand())
        {
            setupCmd.CommandText = """
                CREATE TEMP TABLE rls_owner_force_proof (
                    id uuid PRIMARY KEY,
                    tenant_id uuid NOT NULL
                );
                ALTER TABLE pg_temp.rls_owner_force_proof ENABLE ROW LEVEL SECURITY;
                ALTER TABLE pg_temp.rls_owner_force_proof FORCE ROW LEVEL SECURITY;
                CREATE POLICY "rls_select" ON pg_temp.rls_owner_force_proof
                    FOR SELECT USING ((SELECT "core".rls_is_bypass()) OR tenant_id = (SELECT "core".rls_current_tenant_id()));
                CREATE POLICY "rls_insert" ON pg_temp.rls_owner_force_proof
                    FOR INSERT WITH CHECK ((SELECT "core".rls_is_bypass()) OR tenant_id = (SELECT "core".rls_current_tenant_id()));
                """;
            await setupCmd.ExecuteNonQueryAsync();
        }

        // Insert Tenant A & Tenant B rows under their respective tenant contexts.
        await using (var txA = await appConn.BeginTransactionAsync())
        {
            await RlsPostgreSqlFixture.StampSessionAsync(
                appConn,
                txA,
                new RlsSessionContextSnapshot(
                    tenantA,
                    tenantA,
                    [],
                    false,
                    Core.Domain.RowLevelSecurity.RlsElevationReason.None
                )
            );
            await using var insA = appConn.CreateCommand();
            insA.Transaction = txA;
            insA.CommandText =
                "INSERT INTO pg_temp.rls_owner_force_proof (id, tenant_id) VALUES (@id, @tid);";
            insA.Parameters.AddWithValue("id", Guid.NewGuid());
            insA.Parameters.AddWithValue("tid", tenantA);
            await insA.ExecuteNonQueryAsync();
            await txA.CommitAsync();
        }

        await using (var txB = await appConn.BeginTransactionAsync())
        {
            await RlsPostgreSqlFixture.StampSessionAsync(
                appConn,
                txB,
                new RlsSessionContextSnapshot(
                    tenantB,
                    tenantB,
                    [],
                    false,
                    Core.Domain.RowLevelSecurity.RlsElevationReason.None
                )
            );
            await using var insB = appConn.CreateCommand();
            insB.Transaction = txB;
            insB.CommandText =
                "INSERT INTO pg_temp.rls_owner_force_proof (id, tenant_id) VALUES (@id, @tid);";
            insB.Parameters.AddWithValue("id", Guid.NewGuid());
            insB.Parameters.AddWithValue("tid", tenantB);
            await insB.ExecuteNonQueryAsync();
            await txB.CommitAsync();
        }

        // Unset session context: even as TABLE OWNER, FORCE ROW LEVEL SECURITY returns 0 rows!
        await using (var unsetCmd = appConn.CreateCommand())
        {
            unsetCmd.CommandText = "SELECT count(*) FROM pg_temp.rls_owner_force_proof;";
            Assert.Equal(0L, Convert.ToInt64(await unsetCmd.ExecuteScalarAsync()));
        }

        // Tenant A session context: TABLE OWNER sees only 1 row (Tenant A), 0 Tenant B rows!
        await using (var txVerify = await appConn.BeginTransactionAsync())
        {
            await RlsPostgreSqlFixture.StampSessionAsync(
                appConn,
                txVerify,
                new RlsSessionContextSnapshot(
                    tenantA,
                    tenantA,
                    [],
                    false,
                    Core.Domain.RowLevelSecurity.RlsElevationReason.None
                )
            );
            await using var queryCmd = appConn.CreateCommand();
            queryCmd.Transaction = txVerify;
            queryCmd.CommandText = "SELECT tenant_id FROM pg_temp.rls_owner_force_proof;";
            var visibleTenants = new List<Guid>();
            await using (var reader = await queryCmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    visibleTenants.Add(reader.GetGuid(0));
                }
            }
            visibleTenants.Should().Equal(tenantA);
            await txVerify.CommitAsync();
        }
    }

    private async Task CleanupSeededRowsAsync(
        Guid leadAId,
        Guid leadBId,
        Guid invoiceAId,
        Guid invoiceBId,
        Guid customerAccountAId,
        Guid customerAccountBId,
        Guid userAId,
        Guid userBId,
        Guid userPlatformId,
        Guid tenantA,
        Guid tenantB,
        Guid customFieldAId,
        Guid customFieldBId,
        Guid customFieldGlobalId,
        Guid customFieldPlatformOnlyId,
        Guid apiKeyAId,
        Guid apiKeyBId,
        Guid reservationAId,
        Guid reservationBId,
        Guid resourceAId,
        Guid resourceBId,
        Guid dsrAId,
        Guid dsrBId,
        Guid dsrPlatformId,
        Guid regProfileId
    )
    {
        await using var conn = await _fixture.OpenMigratorConnectionAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            DELETE FROM crm.crm_leads WHERE id IN (@leadA, @leadB);
            DELETE FROM entitlements.invoices WHERE id IN (@invA, @invB);
            DELETE FROM identity.customer_accounts WHERE id IN (@uA, @uB);
            DELETE FROM identity.users WHERE id IN (@aA, @aB, @aP);
            DELETE FROM identity.tenants WHERE id IN (@tA, @tB);
            DELETE FROM customfields.custom_fields WHERE id IN (@cfA, @cfB, @cfG, @cfP);
            DELETE FROM integrations.api_keys WHERE id IN (@kA, @kB);
            DELETE FROM venue.reservations WHERE id IN (@rA, @rB);
            DELETE FROM venue.schedulable_resources WHERE id IN (@srA, @srB);
            DELETE FROM compliance.data_subject_requests WHERE id IN (@dA, @dB, @dP);
            DELETE FROM compliance.regulation_profiles WHERE id = @reg;
            """;
        cmd.Parameters.AddWithValue("leadA", leadAId);
        cmd.Parameters.AddWithValue("leadB", leadBId);
        cmd.Parameters.AddWithValue("invA", invoiceAId);
        cmd.Parameters.AddWithValue("invB", invoiceBId);
        cmd.Parameters.AddWithValue("uA", customerAccountAId);
        cmd.Parameters.AddWithValue("uB", customerAccountBId);
        cmd.Parameters.AddWithValue("aA", userAId);
        cmd.Parameters.AddWithValue("aB", userBId);
        cmd.Parameters.AddWithValue("aP", userPlatformId);
        cmd.Parameters.AddWithValue("tA", tenantA);
        cmd.Parameters.AddWithValue("tB", tenantB);
        cmd.Parameters.AddWithValue("cfA", customFieldAId);
        cmd.Parameters.AddWithValue("cfB", customFieldBId);
        cmd.Parameters.AddWithValue("cfG", customFieldGlobalId);
        cmd.Parameters.AddWithValue("cfP", customFieldPlatformOnlyId);
        cmd.Parameters.AddWithValue("kA", apiKeyAId);
        cmd.Parameters.AddWithValue("kB", apiKeyBId);
        cmd.Parameters.AddWithValue("rA", reservationAId);
        cmd.Parameters.AddWithValue("rB", reservationBId);
        cmd.Parameters.AddWithValue("srA", resourceAId);
        cmd.Parameters.AddWithValue("srB", resourceBId);
        cmd.Parameters.AddWithValue("dA", dsrAId);
        cmd.Parameters.AddWithValue("dB", dsrBId);
        cmd.Parameters.AddWithValue("dP", dsrPlatformId);
        cmd.Parameters.AddWithValue("reg", regProfileId);
        await cmd.ExecuteNonQueryAsync();
    }
}
