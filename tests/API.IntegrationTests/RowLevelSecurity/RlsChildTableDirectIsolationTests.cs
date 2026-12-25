using AstraFlow.Assertions;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Infrastructure.Persistence;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live zero-mock PostgreSQL verification of direct child-table Row-Level Security isolation,
/// covering BOTH denormalized Tier C tables (<c>webhook_delivery_logs</c>, <c>api_key_usage_logs</c>,
/// <c>invoice_line_items</c>, <c>dsr_module_executions</c>, <c>device_registrations</c>,
/// <c>refresh_tokens</c>, <c>admin_passkeys</c>, <c>scope_grants</c>) AND parent-FK <c>EXISTS</c>
/// join tables (<c>role_permissions</c>, <c>admin_user_groups</c>).
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsChildTableDirectIsolationTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsChildTableDirectIsolationTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task DenormalizedAndParentFkChildTables_EnforceDirectReadAndWriteIsolationUnderScripeApp()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        // Integrations parents & children
        var subAId = Guid.NewGuid();
        var subBId = Guid.NewGuid();
        var whLogAId = Guid.NewGuid();
        var whLogBId = Guid.NewGuid();
        var apiKeyAId = Guid.NewGuid();
        var apiKeyBId = Guid.NewGuid();
        var usageAId = Guid.NewGuid();
        var usageBId = Guid.NewGuid();

        // Entitlements parents & children
        var invAId = Guid.NewGuid();
        var invBId = Guid.NewGuid();
        var lineAId = Guid.NewGuid();
        var lineBId = Guid.NewGuid();

        // Compliance parents & children
        var regProfileId = Guid.NewGuid();
        var dsrAId = Guid.NewGuid();
        var dsrBId = Guid.NewGuid();
        var dsrExecAId = Guid.NewGuid();
        var dsrExecBId = Guid.NewGuid();

        // Identity parents, denormalized children, and parent-FK EXISTS join tables
        var adminAId = Guid.NewGuid();
        var adminBId = Guid.NewGuid();
        var devAId = Guid.NewGuid();
        var devBId = Guid.NewGuid();
        var rtAId = Guid.NewGuid();
        var rtBId = Guid.NewGuid();
        var passkeyAId = Guid.NewGuid();
        var passkeyBId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var grantAId = Guid.NewGuid();
        var grantBId = Guid.NewGuid();
        var roleAId = Guid.NewGuid();
        var roleBId = Guid.NewGuid();
        var rolePermAId = Guid.NewGuid();
        var rolePermBId = Guid.NewGuid();
        var groupAId = Guid.NewGuid();
        var groupBId = Guid.NewGuid();
        var adminGroupAId = Guid.NewGuid();
        var adminGroupBId = Guid.NewGuid();

        try
        {
            // ── 1. Seed Integrations (WebhookDeliveryLog + ApiKeyUsageLog) ──
            await using (
                var intMig = _fixture.CreateMigratorContext<PostgreSqlIntegrationsDbContext>()
            )
            {
                intMig.WebhookSubscriptions.AddRange(
                    new WebhookSubscription
                    {
                        Id = subAId,
                        TenantId = tenantA,
                        Url = $"https://a-{suffix}.example.test/hook",
                        Secret = $"sec-a-{suffix}",
                        Events = ["lead.created"],
                    },
                    new WebhookSubscription
                    {
                        Id = subBId,
                        TenantId = tenantB,
                        Url = $"https://b-{suffix}.example.test/hook",
                        Secret = $"sec-b-{suffix}",
                        Events = ["lead.created"],
                    }
                );
                intMig.WebhookDeliveryLogs.AddRange(
                    new WebhookDeliveryLog
                    {
                        Id = whLogAId,
                        SubscriptionId = subAId,
                        TenantId = tenantA,
                        EventDeliveryId = Guid.NewGuid(),
                        EventTenantId = tenantA,
                        EventType = "lead.created",
                        PayloadJson = "{}",
                        RequestUrl = $"https://a-{suffix}.example.test/hook",
                        HttpStatusCode = 200,
                        AttemptNumber = 1,
                        IsSuccess = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    new WebhookDeliveryLog
                    {
                        Id = whLogBId,
                        SubscriptionId = subBId,
                        TenantId = tenantB,
                        EventDeliveryId = Guid.NewGuid(),
                        EventTenantId = tenantB,
                        EventType = "lead.created",
                        PayloadJson = "{}",
                        RequestUrl = $"https://b-{suffix}.example.test/hook",
                        HttpStatusCode = 200,
                        AttemptNumber = 1,
                        IsSuccess = true,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
                intMig.ApiKeys.AddRange(
                    new ApiKey
                    {
                        Id = apiKeyAId,
                        TenantId = tenantA,
                        Name = $"ChildKeyA-{suffix}",
                        Prefix = "cka",
                        KeyHash = $"cka_hash_{suffix}",
                        Scopes = "read",
                    },
                    new ApiKey
                    {
                        Id = apiKeyBId,
                        TenantId = tenantB,
                        Name = $"ChildKeyB-{suffix}",
                        Prefix = "ckb",
                        KeyHash = $"ckb_hash_{suffix}",
                        Scopes = "read",
                    }
                );
                intMig.ApiKeyUsageLogs.AddRange(
                    new ApiKeyUsageLog
                    {
                        Id = usageAId,
                        ApiKeyId = apiKeyAId,
                        TenantId = tenantA,
                        Endpoint = "/api/v1/a",
                        Method = "GET",
                        StatusCode = 200,
                        ResponseTimeMs = 12,
                    },
                    new ApiKeyUsageLog
                    {
                        Id = usageBId,
                        ApiKeyId = apiKeyBId,
                        TenantId = tenantB,
                        Endpoint = "/api/v1/b",
                        Method = "GET",
                        StatusCode = 200,
                        ResponseTimeMs = 15,
                    }
                );
                await intMig.SaveChangesAsync();
            }

            // ── 2. Seed Entitlements (InvoiceLineItem) ──
            await using (
                var entMig = _fixture.CreateMigratorContext<PostgreSqlEntitlementsDbContext>()
            )
            {
                entMig.Invoices.AddRange(
                    new Invoice
                    {
                        Id = invAId,
                        TenantId = tenantA,
                        InvoiceNumber = $"CHI-A-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 10m,
                        Total = 10m,
                    },
                    new Invoice
                    {
                        Id = invBId,
                        TenantId = tenantB,
                        InvoiceNumber = $"CHI-B-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 20m,
                        Total = 20m,
                    }
                );
                entMig.InvoiceLineItems.AddRange(
                    new InvoiceLineItem
                    {
                        Id = lineAId,
                        InvoiceId = invAId,
                        TenantId = tenantA,
                        Description = "Line A",
                        Quantity = 1,
                        UnitPrice = 10m,
                        Total = 10m,
                    },
                    new InvoiceLineItem
                    {
                        Id = lineBId,
                        InvoiceId = invBId,
                        TenantId = tenantB,
                        Description = "Line B",
                        Quantity = 1,
                        UnitPrice = 20m,
                        Total = 20m,
                    }
                );
                await entMig.SaveChangesAsync();
            }

            // ── 3. Seed Compliance (DsrModuleExecution) ──
            await using (
                var compMig = _fixture.CreateMigratorContext<PostgreSqlComplianceDbContext>()
            )
            {
                compMig.RegulationProfiles.Add(
                    new RegulationProfile
                    {
                        Id = regProfileId,
                        Code = $"C{suffix[..6]}",
                        Name = $"ChildReg-{suffix}",
                    }
                );
                compMig.DataSubjectRequests.AddRange(
                    new DataSubjectRequest
                    {
                        Id = dsrAId,
                        TenantId = tenantA,
                        SubjectType = SubjectType.Admin,
                        SubjectId = adminAId,
                        SubjectEmail = $"c-dsr-a-{suffix}@rls.test",
                        RequestType = DsrRequestType.Export,
                        RegulationProfileId = regProfileId,
                        Deadline = DateTime.UtcNow.AddDays(30),
                    },
                    new DataSubjectRequest
                    {
                        Id = dsrBId,
                        TenantId = tenantB,
                        SubjectType = SubjectType.Admin,
                        SubjectId = adminBId,
                        SubjectEmail = $"c-dsr-b-{suffix}@rls.test",
                        RequestType = DsrRequestType.Export,
                        RegulationProfileId = regProfileId,
                        Deadline = DateTime.UtcNow.AddDays(30),
                    }
                );
                compMig.DsrModuleExecutions.AddRange(
                    new DsrModuleExecution
                    {
                        Id = dsrExecAId,
                        DataSubjectRequestId = dsrAId,
                        TenantId = tenantA,
                        ModuleName = "Identity",
                        IsCompleted = true,
                    },
                    new DsrModuleExecution
                    {
                        Id = dsrExecBId,
                        DataSubjectRequestId = dsrBId,
                        TenantId = tenantB,
                        ModuleName = "Identity",
                        IsCompleted = true,
                    }
                );
                await compMig.SaveChangesAsync();
            }

            // ── 4. Seed Identity (DeviceRegistration, RefreshToken, AdminPasskey, ScopeGrant, RolePermission, AdminUserGroup) ──
            await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
            {
                idMig.Tenants.AddRange(
                    new Tenant
                    {
                        Id = tenantA,
                        Name = $"ChildTA-{suffix}",
                        Code = $"cta-{suffix}",
                    },
                    new Tenant
                    {
                        Id = tenantB,
                        Name = $"ChildTB-{suffix}",
                        Code = $"ctb-{suffix}",
                    }
                );
                idMig.Users.AddRange(
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminAId,
                        TenantId = tenantA,
                        Username = $"ch-adm-a-{suffix}",
                        Email = $"ch-adm-a-{suffix}@rls.test",
                        PasswordHash = "hash",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminBId,
                        TenantId = tenantB,
                        Username = $"ch-adm-b-{suffix}",
                        Email = $"ch-adm-b-{suffix}@rls.test",
                        PasswordHash = "hash",
                    }
                );
                idMig.Permissions.Add(
                    new Permission
                    {
                        Id = permId,
                        Resource = $"rls_child_{suffix}",
                        Action = "view",
                    }
                );
                idMig.Roles.AddRange(
                    new Role
                    {
                        Id = roleAId,
                        TenantId = tenantA,
                        NameEn = $"RoleA-{suffix}",
                        NameAr = "دور أ",
                        Code = $"RA_{suffix}",
                    },
                    new Role
                    {
                        Id = roleBId,
                        TenantId = tenantB,
                        NameEn = $"RoleB-{suffix}",
                        NameAr = "دور ب",
                        Code = $"RB_{suffix}",
                    }
                );
                idMig.UserGroups.AddRange(
                    new UserGroup
                    {
                        Id = groupAId,
                        TenantId = tenantA,
                        NameEn = $"GrpA-{suffix}",
                        NameAr = "مجموعة أ",
                        Code = $"GA_{suffix}",
                    },
                    new UserGroup
                    {
                        Id = groupBId,
                        TenantId = tenantB,
                        NameEn = $"GrpB-{suffix}",
                        NameAr = "مجموعة ب",
                        Code = $"GB_{suffix}",
                    }
                );
                idMig.DeviceRegistrations.AddRange(
                    new DeviceRegistration
                    {
                        Id = devAId,
                        UserId = adminAId,
                        TenantId = tenantA,
                        DeviceIdentifier = $"dev-a-{suffix}",
                        RegisteredAt = DateTime.UtcNow,
                        LastSeenAt = DateTime.UtcNow,
                    },
                    new DeviceRegistration
                    {
                        Id = devBId,
                        UserId = adminBId,
                        TenantId = tenantB,
                        DeviceIdentifier = $"dev-b-{suffix}",
                        RegisteredAt = DateTime.UtcNow,
                        LastSeenAt = DateTime.UtcNow,
                    }
                );
                idMig.RefreshTokens.AddRange(
                    new RefreshToken
                    {
                        Id = rtAId,
                        UserId = adminAId,
                        TenantId = tenantA,
                        Token = $"rt-a-{suffix}",
                        ExpiresAt = DateTime.UtcNow.AddDays(7),
                    },
                    new RefreshToken
                    {
                        Id = rtBId,
                        UserId = adminBId,
                        TenantId = tenantB,
                        Token = $"rt-b-{suffix}",
                        ExpiresAt = DateTime.UtcNow.AddDays(7),
                    }
                );
                idMig.UserPasskeys.AddRange(
                    new UserPasskey
                    {
                        Id = passkeyAId,
                        UserId = adminAId,
                        TenantId = tenantA,
                        CredentialId = $"cred-a-{suffix}",
                        PublicKey = "pub-a",
                        DeviceName = "Key A",
                    },
                    new UserPasskey
                    {
                        Id = passkeyBId,
                        UserId = adminBId,
                        TenantId = tenantB,
                        CredentialId = $"cred-b-{suffix}",
                        PublicKey = "pub-b",
                        DeviceName = "Key B",
                    }
                );
                idMig.ScopeGrants.AddRange(
                    new ScopeGrant
                    {
                        Id = grantAId,
                        UserId = adminAId,
                        TenantId = tenantA,
                        PermissionId = permId,
                        Scope = "own_tenant",
                        GrantedAt = DateTime.UtcNow,
                        GrantedByUserId = adminAId,
                    },
                    new ScopeGrant
                    {
                        Id = grantBId,
                        UserId = adminBId,
                        TenantId = tenantB,
                        PermissionId = permId,
                        Scope = "own_tenant",
                        GrantedAt = DateTime.UtcNow,
                        GrantedByUserId = adminBId,
                    }
                );
                idMig.RolePermissions.AddRange(
                    new RolePermission
                    {
                        Id = rolePermAId,
                        RoleId = roleAId,
                        PermissionId = permId,
                    },
                    new RolePermission
                    {
                        Id = rolePermBId,
                        RoleId = roleBId,
                        PermissionId = permId,
                    }
                );
                idMig.UserGroupMemberships.AddRange(
                    new UserGroupMembership
                    {
                        Id = adminGroupAId,
                        UserId = adminAId,
                        UserGroupId = groupAId,
                    },
                    new UserGroupMembership
                    {
                        Id = adminGroupBId,
                        UserId = adminBId,
                        UserGroupId = groupBId,
                    }
                );
                await idMig.SaveChangesAsync();
            }

            // ── 5. Direct .IgnoreQueryFilters() attacks as Tenant A scripe_app across ALL 10 child tables ──
            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername($"child-attacker-{suffix}")
                .ForTenant(tenantA);

            await using (
                var intApp = _fixture.CreateAppContext<PostgreSqlIntegrationsDbContext>(tenantAUser)
            )
            {
                (
                    await intApp
                        .WebhookDeliveryLogs.IgnoreQueryFilters()
                        .Where(x => x.Id == whLogAId || x.Id == whLogBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(whLogAId);

                (
                    await intApp
                        .ApiKeyUsageLogs.IgnoreQueryFilters()
                        .Where(x => x.Id == usageAId || x.Id == usageBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(usageAId);
            }

            await using (
                var entApp = _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(tenantAUser)
            )
            {
                (
                    await entApp
                        .InvoiceLineItems.IgnoreQueryFilters()
                        .Where(x => x.Id == lineAId || x.Id == lineBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(lineAId);
            }

            await using (
                var compApp = _fixture.CreateAppContext<PostgreSqlComplianceDbContext>(tenantAUser)
            )
            {
                (
                    await compApp
                        .DsrModuleExecutions.IgnoreQueryFilters()
                        .Where(x => x.Id == dsrExecAId || x.Id == dsrExecBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(dsrExecAId);
            }

            await using (
                var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(tenantAUser)
            )
            {
                (
                    await idApp
                        .DeviceRegistrations.IgnoreQueryFilters()
                        .Where(x => x.Id == devAId || x.Id == devBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(devAId);

                (
                    await idApp
                        .RefreshTokens.IgnoreQueryFilters()
                        .Where(x => x.Id == rtAId || x.Id == rtBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(rtAId);

                (
                    await idApp
                        .UserPasskeys.IgnoreQueryFilters()
                        .Where(x => x.Id == passkeyAId || x.Id == passkeyBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(passkeyAId);

                (
                    await idApp
                        .ScopeGrants.IgnoreQueryFilters()
                        .Where(x => x.Id == grantAId || x.Id == grantBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(grantAId);

                // Parent-FK EXISTS join tables
                (
                    await idApp
                        .RolePermissions.IgnoreQueryFilters()
                        .Where(x => x.Id == rolePermAId || x.Id == rolePermBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(rolePermAId);

                (
                    await idApp
                        .UserGroupMemberships.IgnoreQueryFilters()
                        .Where(x => x.Id == adminGroupAId || x.Id == adminGroupBId)
                        .Select(x => x.Id)
                        .ToListAsync()
                )
                    .Should()
                    .Equal(adminGroupAId);
            }

            // ── 6. Raw SQL cross-tenant write attacks against parent-FK EXISTS join tables -> 42501 & 0-row delete ──
            await using var rawApp = await _fixture.OpenAppConnectionAsync();

            // 6a. Forged INSERT into identity.role_permissions referencing Tenant B's Role -> 42501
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

                await using var insRp = rawApp.CreateCommand();
                insRp.Transaction = tx;
                insRp.CommandText = """
                    INSERT INTO identity.role_permissions (id, role_id, permission_id, is_active, is_deleted, created_at)
                    VALUES (@id, @roleB, @perm, true, false, now());
                    """;
                insRp.Parameters.AddWithValue("id", Guid.NewGuid());
                insRp.Parameters.AddWithValue("roleB", roleBId);
                insRp.Parameters.AddWithValue("perm", permId);

                var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                    insRp.ExecuteNonQueryAsync()
                );
                ex.SqlState.Should().Be("42501");
                await tx.RollbackAsync();
            }

            // 6b. Forged INSERT into identity.user_group_memberships referencing Tenant B's Admin -> 42501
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

                await using var insAug = rawApp.CreateCommand();
                insAug.Transaction = tx;
                insAug.CommandText = """
                    INSERT INTO identity.user_group_memberships (id, user_id, user_group_id, is_active, is_deleted, created_at)
                    VALUES (@id, @adminB, @groupB, true, false, now());
                    """;
                insAug.Parameters.AddWithValue("id", Guid.NewGuid());
                insAug.Parameters.AddWithValue("adminB", adminBId);
                insAug.Parameters.AddWithValue("groupB", groupBId);

                var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                    insAug.ExecuteNonQueryAsync()
                );
                ex.SqlState.Should().Be("42501");
                await tx.RollbackAsync();
            }

            // 6c. Forged DELETE against Tenant B child rows -> 0 rows affected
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

                var deleteChecks = new (string Table, Guid ForeignId)[]
                {
                    ("integrations.webhook_delivery_logs", whLogBId),
                    ("integrations.api_key_usage_logs", usageBId),
                    ("entitlements.invoice_line_items", lineBId),
                    ("compliance.dsr_module_executions", dsrExecBId),
                    ("identity.device_registrations", devBId),
                    ("identity.refresh_tokens", rtBId),
                    ("identity.user_passkeys", passkeyBId),
                    ("identity.scope_grants", grantBId),
                    ("identity.role_permissions", rolePermBId),
                    ("identity.user_group_memberships", adminGroupBId),
                };

                foreach (var (table, foreignId) in deleteChecks)
                {
                    await using var delCmd = rawApp.CreateCommand();
                    delCmd.Transaction = tx;
                    delCmd.CommandText = $"DELETE FROM {table} WHERE id = @id;";
                    delCmd.Parameters.AddWithValue("id", foreignId);
                    var affected = await delCmd.ExecuteNonQueryAsync();
                    Assert.Equal(0, affected);
                }

                await tx.CommitAsync();
            }
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM integrations.webhook_delivery_logs WHERE id IN (@whA, @whB);
                DELETE FROM integrations.webhook_subscriptions WHERE id IN (@subA, @subB);
                DELETE FROM integrations.api_key_usage_logs WHERE id IN (@uA, @uB);
                DELETE FROM integrations.api_keys WHERE id IN (@kA, @kB);
                DELETE FROM entitlements.invoice_line_items WHERE id IN (@liA, @liB);
                DELETE FROM entitlements.invoices WHERE id IN (@invA, @invB);
                DELETE FROM compliance.dsr_module_executions WHERE id IN (@deA, @deB);
                DELETE FROM compliance.data_subject_requests WHERE id IN (@dA, @dB);
                DELETE FROM compliance.regulation_profiles WHERE id = @reg;
                DELETE FROM identity.role_permissions WHERE id IN (@rpA, @rpB);
                DELETE FROM identity.user_group_memberships WHERE id IN (@augA, @augB);
                DELETE FROM identity.scope_grants WHERE id IN (@sgA, @sgB);
                DELETE FROM identity.user_passkeys WHERE id IN (@pkA, @pkB);
                DELETE FROM identity.refresh_tokens WHERE id IN (@rtA, @rtB);
                DELETE FROM identity.device_registrations WHERE id IN (@devA, @devB);
                DELETE FROM identity.user_groups WHERE id IN (@gA, @gB);
                DELETE FROM identity.roles WHERE id IN (@rA, @rB);
                DELETE FROM identity.permissions WHERE id = @perm;
                DELETE FROM identity.users WHERE id IN (@admA, @admB);
                DELETE FROM identity.tenants WHERE id IN (@tA, @tB);
                """;
            cmd.Parameters.AddWithValue("whA", whLogAId);
            cmd.Parameters.AddWithValue("whB", whLogBId);
            cmd.Parameters.AddWithValue("subA", subAId);
            cmd.Parameters.AddWithValue("subB", subBId);
            cmd.Parameters.AddWithValue("uA", usageAId);
            cmd.Parameters.AddWithValue("uB", usageBId);
            cmd.Parameters.AddWithValue("kA", apiKeyAId);
            cmd.Parameters.AddWithValue("kB", apiKeyBId);
            cmd.Parameters.AddWithValue("liA", lineAId);
            cmd.Parameters.AddWithValue("liB", lineBId);
            cmd.Parameters.AddWithValue("invA", invAId);
            cmd.Parameters.AddWithValue("invB", invBId);
            cmd.Parameters.AddWithValue("deA", dsrExecAId);
            cmd.Parameters.AddWithValue("deB", dsrExecBId);
            cmd.Parameters.AddWithValue("dA", dsrAId);
            cmd.Parameters.AddWithValue("dB", dsrBId);
            cmd.Parameters.AddWithValue("reg", regProfileId);
            cmd.Parameters.AddWithValue("rpA", rolePermAId);
            cmd.Parameters.AddWithValue("rpB", rolePermBId);
            cmd.Parameters.AddWithValue("augA", adminGroupAId);
            cmd.Parameters.AddWithValue("augB", adminGroupBId);
            cmd.Parameters.AddWithValue("sgA", grantAId);
            cmd.Parameters.AddWithValue("sgB", grantBId);
            cmd.Parameters.AddWithValue("pkA", passkeyAId);
            cmd.Parameters.AddWithValue("pkB", passkeyBId);
            cmd.Parameters.AddWithValue("rtA", rtAId);
            cmd.Parameters.AddWithValue("rtB", rtBId);
            cmd.Parameters.AddWithValue("devA", devAId);
            cmd.Parameters.AddWithValue("devB", devBId);
            cmd.Parameters.AddWithValue("gA", groupAId);
            cmd.Parameters.AddWithValue("gB", groupBId);
            cmd.Parameters.AddWithValue("rA", roleAId);
            cmd.Parameters.AddWithValue("rB", roleBId);
            cmd.Parameters.AddWithValue("perm", permId);
            cmd.Parameters.AddWithValue("admA", adminAId);
            cmd.Parameters.AddWithValue("admB", adminBId);
            cmd.Parameters.AddWithValue("tA", tenantA);
            cmd.Parameters.AddWithValue("tB", tenantB);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
