using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live zero-mock PostgreSQL verification of all seven SCRIPE principal and execution modes
/// against <c>scripe_app</c> (<c>NOSUPERUSER NOBYPASSRLS</c>):
/// (1) Tenant Admin, (2) Platform Protected Admin, (3) Non-Protected Tenantless Caller (fail-closed),
/// (4) Parent-to-Child Hierarchy (<see cref="RlsHierarchyScope"/>), (5) Standing <c>TenantMembership</c>,
/// (6) Anonymous Pre-Auth (<see cref="RlsElevationReason.PreAuthLookup"/> / <see cref="RlsElevationReason.WebhookIngress"/>),
/// and (7) Background Jobs &amp; Seeders (<see cref="RlsElevationReason.SystemSeeder"/> / <see cref="RlsElevationReason.BackgroundJob"/> / <see cref="RlsElevationReason.ComplianceDsr"/>).
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsPrincipalAndModeMatrixTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsPrincipalAndModeMatrixTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task AllSevenPrincipalAndExecutionModes_EnforceExactRowVisibilityBoundaries()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        var memberTargetTenant = Guid.NewGuid();

        var leadParentId = Guid.NewGuid();
        var leadChildId = Guid.NewGuid();
        var leadSiblingId = Guid.NewGuid();
        var leadMemberTargetId = Guid.NewGuid();

        var adminParentId = Guid.NewGuid();
        var adminChildId = Guid.NewGuid();
        var adminPlatformId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();

        var allLeadIds = new[] { leadParentId, leadChildId, leadSiblingId, leadMemberTargetId };
        var allAdminIds = new[] { adminParentId, adminChildId, adminPlatformId };

        try
        {
            // Seed tenants, admins, membership, and CRM leads via scripe_migrator.
            await using (var idMig = _fixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
            {
                idMig.Tenants.AddRange(
                    new Tenant
                    {
                        Id = parentTenant,
                        Name = $"Parent-{suffix}",
                        Code = $"par-{suffix}",
                        HierarchyLevel = 0,
                    },
                    new Tenant
                    {
                        Id = childTenant,
                        Name = $"Child-{suffix}",
                        Code = $"chd-{suffix}",
                        ParentTenantId = parentTenant,
                        HierarchyLevel = 1,
                    },
                    new Tenant
                    {
                        Id = siblingTenant,
                        Name = $"Sibling-{suffix}",
                        Code = $"sib-{suffix}",
                        HierarchyLevel = 0,
                    },
                    new Tenant
                    {
                        Id = memberTargetTenant,
                        Name = $"MemberTarget-{suffix}",
                        Code = $"mem-{suffix}",
                        HierarchyLevel = 0,
                    }
                );
                idMig.Users.AddRange(
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminParentId,
                        TenantId = parentTenant,
                        Username = $"m-adm-par-{suffix}",
                        Email = $"m-adm-par-{suffix}@rls.test",
                        PasswordHash = "hash",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminChildId,
                        TenantId = childTenant,
                        Username = $"m-adm-chd-{suffix}",
                        Email = $"m-adm-chd-{suffix}@rls.test",
                        PasswordHash = "hash",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminPlatformId,
                        TenantId = null,
                        Username = $"m-adm-plat-{suffix}",
                        Email = $"m-adm-plat-{suffix}@rls.test",
                        PasswordHash = "hash",
                        IsSuperAdmin = true,
                        IsProtected = true,
                    }
                );
                idMig.TenantMemberships.Add(
                    new TenantMembership
                    {
                        Id = membershipId,
                        AdminId = adminParentId,
                        MemberTenantId = memberTargetTenant,
                        GrantedAt = DateTime.UtcNow,
                        GrantedByAdminId = adminPlatformId,
                    }
                );
                await idMig.SaveChangesAsync();
            }

            await using (var crmMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
            {
                crmMig.Leads.AddRange(
                    new CrmLead
                    {
                        Id = leadParentId,
                        TenantId = parentTenant,
                        Title = $"Parent-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadChildId,
                        TenantId = childTenant,
                        Title = $"Child-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadSiblingId,
                        TenantId = siblingTenant,
                        Title = $"Sibling-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadMemberTargetId,
                        TenantId = memberTargetTenant,
                        Title = $"MemberTarget-{suffix}",
                        Currency = "SAR",
                    }
                );
                await crmMig.SaveChangesAsync();
            }

            // ── Mode 1: Tenant Admin (Home = ParentTenant) ──
            {
                var tenantAdmin = FakeCurrentUser
                    .Authenticated()
                    .WithId(adminParentId)
                    .WithUsername("mode1-tenant-admin")
                    .ForTenant(parentTenant);

                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    tenantAdmin
                );
                var visibleLeads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .Select(l => l.Id)
                    .ToListAsync();
                visibleLeads.Should().Equal(leadParentId);

                await using var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    tenantAdmin
                );
                var visibleAdmins = await idApp
                    .Users.IgnoreQueryFilters()
                    .Where(a => allAdminIds.Contains(a.Id))
                    .Select(a => a.Id)
                    .ToListAsync();
                visibleAdmins.Should().Equal(adminParentId);
            }

            // ── Mode 2: Platform Protected Admin (IsPlatformScope = true) ──
            {
                var platformAdmin = FakeCurrentUser
                    .SystemProtectedAdmin()
                    .WithId(adminPlatformId)
                    .WithUsername("mode2-platform-admin")
                    .ForTenant(null);

                // On HybridStrict Identity.Admins: sees ONLY platform (TenantId IS NULL) row without elevation.
                await using var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    platformAdmin
                );
                var visibleAdmins = await idApp
                    .Users.IgnoreQueryFilters()
                    .Where(a => allAdminIds.Contains(a.Id))
                    .Select(a => a.Id)
                    .ToListAsync();
                visibleAdmins.Should().Equal(adminPlatformId);

                // On StrictTenant CRM.Leads: sees 0 rows without explicit drill-down or PlatformCrossTenant elevation.
                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    platformAdmin
                );
                var withoutElevation = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .CountAsync();
                withoutElevation.Should().Be(0);

                // With explicit PlatformCrossTenant elevation: sees all 4 leads, then reverts cleanly after Dispose.
                using (
                    RlsElevationScope.BeginAmbient(
                        RlsElevationReason.PlatformCrossTenant,
                        "Platform cross-tenant verification"
                    )
                )
                {
                    var elevatedCount = await crmApp
                        .Leads.IgnoreQueryFilters()
                        .Where(l => allLeadIds.Contains(l.Id))
                        .CountAsync();
                    elevatedCount.Should().Be(4);
                }

                var afterElevationCount = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .CountAsync();
                afterElevationCount.Should().Be(0);
            }

            // ── Mode 3: Non-Protected Tenantless Caller (fail-closed -> 0 rows) ──
            {
                var tenantlessNonAdmin = FakeCurrentUser
                    .Authenticated()
                    .WithUsername("mode3-tenantless-caller")
                    .AsClientUser()
                    .ForTenant(null);

                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    tenantlessNonAdmin
                );
                var visibleLeads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .CountAsync();
                visibleLeads.Should().Be(0);

                await using var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    tenantlessNonAdmin
                );
                var visibleAdmins = await idApp
                    .Users.IgnoreQueryFilters()
                    .Where(a => allAdminIds.Contains(a.Id))
                    .CountAsync();
                visibleAdmins.Should().Be(0);
            }

            // ── Mode 4: Parent-to-Child Hierarchy (RlsHierarchyScope -> app.allowed_tenant_ids) ──
            {
                var hierarchyAdmin = FakeCurrentUser
                    .Authenticated()
                    .WithId(adminParentId)
                    .WithUsername("mode4-hierarchy-admin")
                    .ForTenant(parentTenant);

                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    hierarchyAdmin
                );
                using (RlsHierarchyScope.Begin([parentTenant, childTenant]))
                {
                    var visibleLeads = await crmApp
                        .Leads.IgnoreQueryFilters()
                        .Where(l => allLeadIds.Contains(l.Id))
                        .Select(l => l.Id)
                        .ToListAsync();

                    Assert.Equal(2, visibleLeads.Count);
                    Assert.Contains(leadParentId, visibleLeads);
                    Assert.Contains(leadChildId, visibleLeads);
                    Assert.DoesNotContain(leadSiblingId, visibleLeads);
                    Assert.DoesNotContain(leadMemberTargetId, visibleLeads);
                }

                // Immediately reverts to parent-only after RlsHierarchyScope.Dispose().
                var afterScopeLeads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .Select(l => l.Id)
                    .ToListAsync();
                afterScopeLeads.Should().Equal(leadParentId);
            }

            // ── Mode 5: Standing TenantMembership (sees ONLY MemberTenantId on business tables) ──
            {
                var memberSwitchedAdmin = FakeCurrentUser
                    .Authenticated()
                    .WithId(adminParentId)
                    .WithUsername("mode5-standing-membership")
                    .ForTenant(parentTenant)
                    .WithPermissions(FakeCurrentUser.DrillDownPermission)
                    .WithTenantContext(memberTargetTenant);

                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    memberSwitchedAdmin
                );
                var visibleLeads = await crmApp
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .Select(l => l.Id)
                    .ToListAsync();
                visibleLeads.Should().Equal(leadMemberTargetId);

                await using var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    memberSwitchedAdmin
                );
                var visibleMemberships = await idApp
                    .TenantMemberships.IgnoreQueryFilters()
                    .Where(m => m.Id == membershipId)
                    .Select(m => m.MemberTenantId)
                    .ToListAsync();
                visibleMemberships.Should().Equal(memberTargetTenant);
            }

            // ── Mode 6: Anonymous Pre-Auth (PreAuthLookup / WebhookIngress -> reverts to fail-closed) ──
            {
                var anonymous = FakeCurrentUser.Anonymous();
                await using var idApp = _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                    anonymous
                );

                Assert.Equal(
                    0,
                    await idApp
                        .Users.IgnoreQueryFilters()
                        .Where(a => a.Id == adminParentId)
                        .CountAsync()
                );

                using (
                    RlsElevationScope.BeginAmbient(
                        RlsElevationReason.PreAuthLookup,
                        "Pre-auth credential lookup verification"
                    )
                )
                {
                    var found = await idApp
                        .Users.IgnoreQueryFilters()
                        .Where(a => a.Id == adminParentId)
                        .Select(a => a.Id)
                        .SingleAsync();
                    found.Should().Be(adminParentId);
                }

                Assert.Equal(
                    0,
                    await idApp
                        .Users.IgnoreQueryFilters()
                        .Where(a => a.Id == adminParentId)
                        .CountAsync()
                );

                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    anonymous
                );
                using (
                    RlsElevationScope.BeginAmbient(
                        RlsElevationReason.WebhookIngress,
                        "Webhook signature tenant lookup verification"
                    )
                )
                {
                    var webhookVisible = await crmApp
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == leadSiblingId)
                        .CountAsync();
                    webhookVisible.Should().Be(1);
                }

                Assert.Equal(
                    0,
                    await crmApp
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == leadSiblingId)
                        .CountAsync()
                );
            }

            // ── Mode 7: Background Jobs & Seeders (SystemSeeder / BackgroundJob / ComplianceDsr) ──
            {
                var workerCaller = FakeCurrentUser.Anonymous();
                await using var crmApp = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                    workerCaller
                );

                foreach (
                    var reason in new[]
                    {
                        RlsElevationReason.SystemSeeder,
                        RlsElevationReason.BackgroundJob,
                        RlsElevationReason.ComplianceDsr,
                    }
                )
                {
                    using (
                        RlsElevationScope.BeginAmbient(
                            reason,
                            $"Background worker verification for {reason}"
                        )
                    )
                    {
                        var visibleCount = await crmApp
                            .Leads.IgnoreQueryFilters()
                            .Where(l => allLeadIds.Contains(l.Id))
                            .CountAsync();
                        visibleCount.Should().Be(4);
                    }

                    // Clean reset immediately after scope disposal!
                    var resetCount = await crmApp
                        .Leads.IgnoreQueryFilters()
                        .Where(l => allLeadIds.Contains(l.Id))
                        .CountAsync();
                    resetCount.Should().Be(0);
                }
            }
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM crm.crm_leads WHERE id = ANY(@leadIds);
                DELETE FROM identity.tenant_memberships WHERE id = @memId;
                DELETE FROM identity.admins WHERE id = ANY(@adminIds);
                DELETE FROM identity.tenants WHERE id = ANY(@tenantIds);
                """;
            cmd.Parameters.AddWithValue("leadIds", allLeadIds);
            cmd.Parameters.AddWithValue("memId", membershipId);
            cmd.Parameters.AddWithValue("adminIds", allAdminIds);
            cmd.Parameters.AddWithValue(
                "tenantIds",
                new[] { childTenant, parentTenant, siblingTenant, memberTargetTenant }
            );
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
