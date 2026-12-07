using AstraFlow.Assertions;
using Core.Application.RowLevelSecurity;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Infrastructure.Persistence;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live PostgreSQL 18.6 adversarial proofs for H-2 Hierarchy Write-Blocking
/// (<see cref="RlsHierarchyScope"/> permits child <c>SELECT</c>, blocks all child DML, reverts
/// on <c>Dispose</c>), 2-hop <c>ChildParentScoped</c> chains (<c>Marketplace</c>
/// <c>DeveloperProfile -&gt; AppListing -&gt; AppSubmission</c> with <c>InheritParentGlobalRead=false</c>),
/// and integer-enum public storefront read fencing (<c>PluginDefinition.Status = 4</c>).
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsHierarchyAndCatalogIsolationTests
{
    private readonly RlsPostgreSqlFixture _fixture;

    public RlsHierarchyAndCatalogIsolationTests(RlsPostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [RlsPostgreSqlFact]
    public async Task HierarchyScope_AllowsChildSelect_BlocksAllChildWrites_AndRevertsOnDispose()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();

        var parentLeadId = Guid.NewGuid();
        var childLeadId = Guid.NewGuid();
        var siblingLeadId = Guid.NewGuid();
        var allLeadIds = new[] { parentLeadId, childLeadId, siblingLeadId };

        await using (var mig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
        {
            mig.Leads.AddRange(
                new CrmLead
                {
                    Id = parentLeadId,
                    TenantId = parentTenant,
                    Title = $"P-{suffix}",
                    Currency = "SAR",
                },
                new CrmLead
                {
                    Id = childLeadId,
                    TenantId = childTenant,
                    Title = $"C-{suffix}",
                    Currency = "SAR",
                },
                new CrmLead
                {
                    Id = siblingLeadId,
                    TenantId = siblingTenant,
                    Title = $"S-{suffix}",
                    Currency = "SAR",
                }
            );
            await mig.SaveChangesAsync();
        }

        try
        {
            var parentUser = FakeCurrentUser.Authenticated().ForTenant(parentTenant);

            // EnableHierarchyScope permits SELECT on parent + child, while forbidding child INSERT/UPDATE/DELETE.
            using (RlsHierarchyScope.Begin([parentTenant, childTenant]))
            {
                await using (
                    var appRead = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(parentUser)
                )
                {
                    var visibleIds = await appRead
                        .Leads.IgnoreQueryFilters()
                        .Where(l => allLeadIds.Contains(l.Id))
                        .Select(l => l.Id)
                        .ToListAsync();

                    Assert.Equal(2, visibleIds.Count);
                    Assert.Contains(parentLeadId, visibleIds);
                    Assert.Contains(childLeadId, visibleIds);

                    var updatedChildRows = await appRead
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == childLeadId)
                        .ExecuteUpdateAsync(s => s.SetProperty(l => l.Title, "TAMPERED"));
                    updatedChildRows.Should().Be(0);

                    var deletedChildRows = await appRead
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == childLeadId)
                        .ExecuteDeleteAsync();
                    deletedChildRows.Should().Be(0);
                }

                // Bypassing EF SaveChanges guard: DB RLS rejects INSERT targeting childTenant with 42501.
                await using (
                    var unguarded = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                        parentUser,
                        includeWriteGuard: false
                    )
                )
                {
                    unguarded.Leads.Add(
                        new CrmLead
                        {
                            Id = Guid.NewGuid(),
                            TenantId = childTenant,
                            Title = $"ForgedChild-{suffix}",
                            Currency = "SAR",
                        }
                    );
                    var dbEx = await Assert.ThrowsAsync<DbUpdateException>(() =>
                        unguarded.SaveChangesAsync()
                    );
                    var pgEx = Assert.IsType<PostgresException>(dbEx.InnerException);
                    pgEx.SqlState.Should().Be("42501");
                }

                // Parent's own row remains writable while hierarchy read scope is active.
                await using (
                    var ownWrite = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(parentUser)
                )
                {
                    var ownUpdated = await ownWrite
                        .Leads.IgnoreQueryFilters()
                        .Where(l => l.Id == parentLeadId)
                        .ExecuteUpdateAsync(s =>
                            s.SetProperty(l => l.Title, $"P-Updated-{suffix}")
                        );
                    ownUpdated.Should().Be(1);
                }
            }

            // Immediately after RlsHierarchyScope.Dispose(): parent sees ONLY parentLeadId.
            await using (
                var afterScope = _fixture.CreateAppContext<PostgreSqlCRMDbContext>(parentUser)
            )
            {
                var afterIds = await afterScope
                    .Leads.IgnoreQueryFilters()
                    .Where(l => allLeadIds.Contains(l.Id))
                    .Select(l => l.Id)
                    .ToListAsync();
                afterIds.Should().Equal(parentLeadId);
            }

            // Verify childLeadId remained intact in PostgreSQL.
            await using var verifyMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            var intact = await verifyMig
                .Leads.IgnoreQueryFilters()
                .SingleAsync(l => l.Id == childLeadId);
            intact.Title.Should().Be($"C-{suffix}");
        }
        finally
        {
            await using var cleanup = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>();
            await cleanup
                .Leads.IgnoreQueryFilters()
                .Where(l => allLeadIds.Contains(l.Id))
                .ExecuteDeleteAsync();
        }
    }

    [RlsPostgreSqlFact]
    public async Task MarketplaceTwoHopChain_And_PluginsPublishedCatalog_EnforcePublicReadVsPrivateWriteFencing()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var devAId = Guid.NewGuid();
        var devBId = Guid.NewGuid();
        var listingAPubId = Guid.NewGuid();
        var listingBPubId = Guid.NewGuid();
        var listingBDraftId = Guid.NewGuid();
        var subAId = Guid.NewGuid();
        var subBPubId = Guid.NewGuid();
        var subBDraftId = Guid.NewGuid();

        var pluginBPubId = Guid.NewGuid();
        var pluginBDraftId = Guid.NewGuid();
        var pluginIds = new[] { pluginBPubId, pluginBDraftId };
        var listingIds = new[] { listingAPubId, listingBPubId, listingBDraftId };
        var subIds = new[] { subAId, subBPubId, subBDraftId };

        await using (var mktMig = _fixture.CreateMigratorContext<PostgreSqlMarketplaceDbContext>())
        {
            mktMig.DeveloperProfiles.AddRange(
                new DeveloperProfile
                {
                    Id = devAId,
                    TenantId = tenantA,
                    DeveloperName = $"DevA-{suffix}",
                },
                new DeveloperProfile
                {
                    Id = devBId,
                    TenantId = tenantB,
                    DeveloperName = $"DevB-{suffix}",
                }
            );
            mktMig.AppListings.AddRange(
                new AppListing
                {
                    Id = listingAPubId,
                    PluginId = Guid.NewGuid(),
                    DeveloperProfileId = devAId,
                    Name = $"AppA-{suffix}",
                    Version = "1.0.0",
                    IsPublished = true,
                },
                new AppListing
                {
                    Id = listingBPubId,
                    PluginId = Guid.NewGuid(),
                    DeveloperProfileId = devBId,
                    Name = $"AppBPub-{suffix}",
                    Version = "1.0.0",
                    IsPublished = true,
                },
                new AppListing
                {
                    Id = listingBDraftId,
                    PluginId = Guid.NewGuid(),
                    DeveloperProfileId = devBId,
                    Name = $"AppBDraft-{suffix}",
                    Version = "0.1.0",
                    IsPublished = false,
                }
            );
            mktMig.AppSubmissions.AddRange(
                new AppSubmission
                {
                    Id = subAId,
                    AppListingId = listingAPubId,
                    PluginVersionId = Guid.NewGuid(),
                    Status = SubmissionStatus.Approved,
                    SubmittedAt = DateTime.UtcNow,
                },
                new AppSubmission
                {
                    Id = subBPubId,
                    AppListingId = listingBPubId,
                    PluginVersionId = Guid.NewGuid(),
                    Status = SubmissionStatus.Approved,
                    SubmittedAt = DateTime.UtcNow,
                },
                new AppSubmission
                {
                    Id = subBDraftId,
                    AppListingId = listingBDraftId,
                    PluginVersionId = Guid.NewGuid(),
                    Status = SubmissionStatus.Submitted,
                    SubmittedAt = DateTime.UtcNow,
                }
            );
            await mktMig.SaveChangesAsync();
        }

        await using (var plugMig = _fixture.CreateMigratorContext<PostgreSqlPluginsDbContext>())
        {
            plugMig.PluginDefinitions.AddRange(
                new PluginDefinition
                {
                    Id = pluginBPubId,
                    Key = $"pub-{suffix}",
                    Name = $"Pub-{suffix}",
                    NameAr = $"PubAr-{suffix}",
                    DeveloperTenantId = tenantB,
                    Status = PluginStatus.Published,
                    Tier = PluginTier.Tier1,
                    Scope = PluginScope.Tenant,
                },
                new PluginDefinition
                {
                    Id = pluginBDraftId,
                    Key = $"draft-{suffix}",
                    Name = $"Draft-{suffix}",
                    NameAr = $"DraftAr-{suffix}",
                    DeveloperTenantId = tenantB,
                    Status = PluginStatus.Draft,
                    Tier = PluginTier.Tier1,
                    Scope = PluginScope.Tenant,
                }
            );
            await plugMig.SaveChangesAsync();
        }

        try
        {
            var userA = FakeCurrentUser.Authenticated().ForTenant(tenantA);

            await using (
                var mktApp = _fixture.CreateAppContext<PostgreSqlMarketplaceDbContext>(userA)
            )
            {
                // Tenant A sees own listing + Tenant B's published storefront listing, NEVER B's draft.
                var visibleListings = await mktApp
                    .AppListings.IgnoreQueryFilters()
                    .Where(x => listingIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync();
                Assert.Equal(2, visibleListings.Count);
                Assert.Contains(listingAPubId, visibleListings);
                Assert.Contains(listingBPubId, visibleListings);

                // 2-hop AppSubmission has InheritParentGlobalRead=false -> B's submissions stay invisible even for published AppListing!
                var visibleSubs = await mktApp
                    .AppSubmissions.IgnoreQueryFilters()
                    .Where(x => subIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync();
                visibleSubs.Should().Equal(subAId);

                // Published storefront row of Tenant B is read-only to Tenant A (0 rows updated/deleted).
                var updForeignListing = await mktApp
                    .AppListings.IgnoreQueryFilters()
                    .Where(x => x.Id == listingBPubId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "HIJACKED"));
                updForeignListing.Should().Be(0);

                var delForeignListing = await mktApp
                    .AppListings.IgnoreQueryFilters()
                    .Where(x => x.Id == listingBPubId)
                    .ExecuteDeleteAsync();
                delForeignListing.Should().Be(0);
            }

            await using (var plugApp = _fixture.CreateAppContext<PostgreSqlPluginsDbContext>(userA))
            {
                // Published PluginDefinition (Status = 4) readable cross-tenant; Draft invisible.
                var visiblePlugins = await plugApp
                    .PluginDefinitions.IgnoreQueryFilters()
                    .Where(x => pluginIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync();
                visiblePlugins.Should().Equal(pluginBPubId);

                var updForeignPlugin = await plugApp
                    .PluginDefinitions.IgnoreQueryFilters()
                    .Where(x => x.Id == pluginBPubId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, "HIJACKED"));
                updForeignPlugin.Should().Be(0);
            }
        }
        finally
        {
            await using var mktClean =
                _fixture.CreateMigratorContext<PostgreSqlMarketplaceDbContext>();
            await mktClean
                .AppSubmissions.IgnoreQueryFilters()
                .Where(x => subIds.Contains(x.Id))
                .ExecuteDeleteAsync();
            await mktClean
                .AppListings.IgnoreQueryFilters()
                .Where(x => listingIds.Contains(x.Id))
                .ExecuteDeleteAsync();
            await mktClean
                .DeveloperProfiles.IgnoreQueryFilters()
                .Where(x => x.Id == devAId || x.Id == devBId)
                .ExecuteDeleteAsync();

            await using var plugClean =
                _fixture.CreateMigratorContext<PostgreSqlPluginsDbContext>();
            await plugClean
                .PluginDefinitions.IgnoreQueryFilters()
                .Where(x => pluginIds.Contains(x.Id))
                .ExecuteDeleteAsync();
        }
    }
}
