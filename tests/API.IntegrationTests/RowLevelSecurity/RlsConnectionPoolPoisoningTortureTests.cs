using System.Collections.Concurrent;
using System.Diagnostics;
using AstraFlow.Assertions;
using Core.Domain.Enums;
using CRM.Domain.Entities;
using CRM.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;
using Xunit.Abstractions;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// High-contention connection pool poisoning torture suite running 64 concurrent tasks × 20
/// iterations (1,280 operations) over a deliberately tiny Npgsql pool (<c>MaxPoolSize=4</c>)
/// as <c>scripe_app</c>, proving zero cross-tenant leaks and zero residual session GUCs on
/// recycled pooled connections.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsConnectionPoolPoisoningTortureTests
{
    private readonly RlsPostgreSqlFixture _fixture;
    private readonly ITestOutputHelper _output;

    public RlsConnectionPoolPoisoningTortureTests(
        RlsPostgreSqlFixture fixture,
        ITestOutputHelper output
    )
    {
        _fixture = fixture;
        _output = output;
    }

    [RlsPostgreSqlFact]
    public async Task TinyPool_64Tasks_x_20Iterations_1280MixedOperations_ZeroCrossTenantLeaks_AndZeroGucBleed()
    {
        const int workerCount = 64;
        const int iterationsPerWorker = 20;
        const int expectedOperations = workerCount * iterationsPerWorker;

        var suffix = Guid.NewGuid().ToString("N")[..10];
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();
        var invoiceAId = Guid.NewGuid();
        var invoiceBId = Guid.NewGuid();
        var lineItemAId = Guid.NewGuid();
        var lineItemBId = Guid.NewGuid();
        var adminPlatformId = Guid.NewGuid();
        var adminAId = Guid.NewGuid();
        var adminBId = Guid.NewGuid();
        var createdTempLeadIds = new ConcurrentBag<Guid>();

        var pooledConnStr = _fixture.BuildPooledAppConnectionString(maxPoolSize: 4, minPoolSize: 1);

        try
        {
            // Seed baseline rows across CRM, Entitlements, and Identity via scripe_migrator.
            await using (var crmMig = _fixture.CreateMigratorContext<PostgreSqlCRMDbContext>())
            {
                crmMig.Leads.AddRange(
                    new CrmLead
                    {
                        Id = leadAId,
                        TenantId = tenantA,
                        Title = $"Torture-A-{suffix}",
                        Currency = "SAR",
                    },
                    new CrmLead
                    {
                        Id = leadBId,
                        TenantId = tenantB,
                        Title = $"Torture-B-{suffix}",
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
                        InvoiceNumber = $"TOR-A-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 50m,
                        Total = 50m,
                        LineItems =
                        [
                            new InvoiceLineItem
                            {
                                Id = lineItemAId,
                                InvoiceId = invoiceAId,
                                TenantId = tenantA,
                                Description = "Line A",
                                Quantity = 1,
                                UnitPrice = 50m,
                                Total = 50m,
                            },
                        ],
                    },
                    new Invoice
                    {
                        Id = invoiceBId,
                        TenantId = tenantB,
                        InvoiceNumber = $"TOR-B-{suffix}",
                        Currency = Currency.USD,
                        SubTotal = 75m,
                        Total = 75m,
                        LineItems =
                        [
                            new InvoiceLineItem
                            {
                                Id = lineItemBId,
                                InvoiceId = invoiceBId,
                                TenantId = tenantB,
                                Description = "Line B",
                                Quantity = 1,
                                UnitPrice = 75m,
                                Total = 75m,
                            },
                        ],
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
                        Name = $"TorA-{suffix}",
                        Code = $"tora-{suffix}",
                    },
                    new Tenant
                    {
                        Id = tenantB,
                        Name = $"TorB-{suffix}",
                        Code = $"torb-{suffix}",
                    }
                );
                idMig.Users.AddRange(
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminAId,
                        TenantId = tenantA,
                        Username = $"tor-adm-a-{suffix}",
                        Email = $"tor-adm-a-{suffix}@rls.test",
                        PasswordHash = "hash",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminBId,
                        TenantId = tenantB,
                        Username = $"tor-adm-b-{suffix}",
                        Email = $"tor-adm-b-{suffix}@rls.test",
                        PasswordHash = "hash",
                    },
                    new global::Identity.Domain.Entities.User
                    {
                        Id = adminPlatformId,
                        TenantId = null,
                        Username = $"tor-adm-p-{suffix}",
                        Email = $"tor-adm-p-{suffix}@rls.test",
                        PasswordHash = "hash",
                        IsSuperAdmin = true,
                    }
                );
                await idMig.SaveChangesAsync();
            }

            var tenantAUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("torture-a")
                .ForTenant(tenantA);
            var tenantBUser = FakeCurrentUser
                .Authenticated()
                .WithUsername("torture-b")
                .ForTenant(tenantB);
            var platformUser = FakeCurrentUser
                .SystemProtectedAdmin()
                .WithUsername("torture-platform")
                .ForTenant(null);
            var anonymousUser = FakeCurrentUser.Anonymous();

            var violations = new ConcurrentBag<string>();
            var completedOps = 0;
            var sw = Stopwatch.StartNew();

            var workers = Enumerable
                .Range(0, workerCount)
                .Select(workerId =>
                    Task.Run(async () =>
                    {
                        var rng = new Random(workerId * 997 + 17);
                        for (var iter = 0; iter < iterationsPerWorker; iter++)
                        {
                            var op = (workerId + iter + rng.Next(0, 9)) % 9;
                            try
                            {
                                switch (op)
                                {
                                    case 0: // Tenant A IgnoreQueryFilters read
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantAUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var rows = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .AsNoTracking()
                                            .Where(l => l.Id == leadAId || l.Id == leadBId)
                                            .Select(l => new { l.Id, l.TenantId })
                                            .ToListAsync();
                                        if (
                                            rows.Count != 1
                                            || rows[0].Id != leadAId
                                            || rows[0].TenantId != tenantA
                                        )
                                        {
                                            violations.Add(
                                                $"Op0 TenantA saw {rows.Count} rows ({string.Join(",", rows.Select(r => r.TenantId))})"
                                            );
                                        }
                                        break;
                                    }
                                    case 1: // Tenant B IgnoreQueryFilters read
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantBUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var rows = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .AsNoTracking()
                                            .Where(l => l.Id == leadAId || l.Id == leadBId)
                                            .Select(l => new { l.Id, l.TenantId })
                                            .ToListAsync();
                                        if (
                                            rows.Count != 1
                                            || rows[0].Id != leadBId
                                            || rows[0].TenantId != tenantB
                                        )
                                        {
                                            violations.Add(
                                                $"Op1 TenantB saw {rows.Count} rows ({string.Join(",", rows.Select(r => r.TenantId))})"
                                            );
                                        }
                                        break;
                                    }
                                    case 2: // Platform admin read on HybridStrict Identity.Admins
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlIdentityDbContext>(
                                                platformUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var rows = await ctx
                                            .Users.IgnoreQueryFilters()
                                            .AsNoTracking()
                                            .Where(a =>
                                                a.Id == adminAId
                                                || a.Id == adminBId
                                                || a.Id == adminPlatformId
                                            )
                                            .Select(a => new { a.Id, a.TenantId })
                                            .ToListAsync();
                                        if (
                                            rows.Count != 1
                                            || rows[0].Id != adminPlatformId
                                            || rows[0].TenantId is not null
                                        )
                                        {
                                            violations.Add(
                                                $"Op2 Platform saw {rows.Count} rows ({string.Join(",", rows.Select(r => r.Id))})"
                                            );
                                        }
                                        break;
                                    }
                                    case 3: // Anonymous / unset fail-closed read
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                anonymousUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var rows = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .AsNoTracking()
                                            .Where(l => l.Id == leadAId || l.Id == leadBId)
                                            .ToListAsync();
                                        if (rows.Count != 0)
                                        {
                                            violations.Add($"Op3 Anonymous saw {rows.Count} rows!");
                                        }
                                        break;
                                    }
                                    case 4: // Explicit committed transaction (Tenant A insert + read)
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantAUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        await using var tx =
                                            await ctx.Database.BeginTransactionAsync();
                                        var tempId = Guid.NewGuid();
                                        createdTempLeadIds.Add(tempId);
                                        ctx.Leads.Add(
                                            new CrmLead
                                            {
                                                Id = tempId,
                                                TenantId = tenantA,
                                                Title = $"TxCommit-{workerId}-{iter}",
                                                Currency = "SAR",
                                            }
                                        );
                                        await ctx.SaveChangesAsync();
                                        var seenForeign = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .AnyAsync(l => l.Id == leadBId);
                                        if (seenForeign)
                                        {
                                            violations.Add("Op4 ExplicitCommit saw Tenant B row!");
                                        }
                                        await tx.CommitAsync();
                                        break;
                                    }
                                    case 5: // Explicit rolled-back transaction (Tenant B)
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantBUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        await using var tx =
                                            await ctx.Database.BeginTransactionAsync();
                                        ctx.Leads.Add(
                                            new CrmLead
                                            {
                                                Id = Guid.NewGuid(),
                                                TenantId = tenantB,
                                                Title = $"TxRollback-{workerId}-{iter}",
                                                Currency = "SAR",
                                            }
                                        );
                                        await ctx.SaveChangesAsync();
                                        var seenForeign = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .AnyAsync(l => l.Id == leadAId);
                                        if (seenForeign)
                                        {
                                            violations.Add(
                                                "Op5 ExplicitRollback saw Tenant A row!"
                                            );
                                        }
                                        await tx.RollbackAsync();
                                        break;
                                    }
                                    case 6: // SplitQuery across Invoice + LineItems under Tenant A
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlEntitlementsDbContext>(
                                                tenantAUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var invoices = await ctx
                                            .Invoices.IgnoreQueryFilters()
                                            .Include(i => i.LineItems)
                                            .AsSplitQuery()
                                            .AsNoTracking()
                                            .Where(i => i.Id == invoiceAId || i.Id == invoiceBId)
                                            .ToListAsync();
                                        if (
                                            invoices.Count != 1
                                            || invoices[0].Id != invoiceAId
                                            || invoices[0].LineItems.Count != 1
                                            || invoices[0].LineItems.First().Id != lineItemAId
                                        )
                                        {
                                            violations.Add(
                                                $"Op6 SplitQuery mismatch: count={invoices.Count}"
                                            );
                                        }
                                        break;
                                    }
                                    case 7: // ExecuteUpdateAsync scoped to Tenant B (must never touch Tenant A)
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantBUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        var affectedForeign = await ctx
                                            .Leads.IgnoreQueryFilters()
                                            .Where(l => l.Id == leadAId)
                                            .ExecuteUpdateAsync(s =>
                                                s.SetProperty(l => l.Title, "POISONED")
                                            );
                                        if (affectedForeign != 0)
                                        {
                                            violations.Add(
                                                $"Op7 ExecuteUpdate modified {affectedForeign} foreign rows!"
                                            );
                                        }
                                        break;
                                    }
                                    case 8: // Intentionally faulted / canceled query on Tenant A -> must cleanly rollback & not poison pool
                                    {
                                        await using var ctx =
                                            _fixture.CreateAppContext<PostgreSqlCRMDbContext>(
                                                tenantAUser,
                                                customConnectionString: pooledConnStr
                                            );
                                        try
                                        {
                                            await ctx
                                                .Leads.IgnoreQueryFilters()
                                                .Where(l => l.Id == leadAId)
                                                .ExecuteUpdateAsync(s =>
                                                    s.SetProperty(l => l.TenantId, tenantB)
                                                );
                                            violations.Add(
                                                "Op8 expected 42501 fault did not throw!"
                                            );
                                        }
                                        catch (PostgresException ex) when (ex.SqlState == "42501")
                                        {
                                            // Expected faulted statement; connection returns to pool cleanly.
                                        }
                                        break;
                                    }
                                }

                                Interlocked.Increment(ref completedOps);
                            }
                            catch (Exception ex)
                            {
                                violations.Add(
                                    $"Worker {workerId} iter {iter} op {op} threw {ex.GetType().Name}: {ex.Message}"
                                );
                            }
                        }
                    })
                )
                .ToArray();

            await Task.WhenAll(workers);
            sw.Stop();

            _output.WriteLine(
                $"Torture completed: {completedOps}/{expectedOperations} ops in {sw.ElapsedMilliseconds} ms on MaxPoolSize=4; violations={violations.Count}."
            );
            foreach (var sample in violations.Take(10))
            {
                _output.WriteLine($"  VIOLATION: {sample}");
            }

            Assert.True(
                violations.IsEmpty,
                $"Expected 0 violations, got {violations.Count}. Samples: {string.Join(" | ", violations.Take(5))}"
            );
            completedOps.Should().Be(expectedOperations);

            // Borrow 8 fresh raw connections from the EXACT same pool and verify 0 residual GUCs!
            for (var probe = 0; probe < 8; probe++)
            {
                await using var rawConn = await _fixture.OpenAppConnectionAsync(pooledConnStr);
                await using var cmd = rawConn.CreateCommand();
                cmd.CommandText = """
                    SELECT
                        coalesce(current_setting('app.current_tenant_id', true), ''),
                        coalesce(current_setting('app.home_tenant_id', true), ''),
                        coalesce(current_setting('app.allowed_tenant_ids', true), ''),
                        coalesce(current_setting('app.is_platform_scope', true), ''),
                        coalesce(current_setting('app.rls_bypass', true), '');
                    """;
                await using var reader = await cmd.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.Equal(string.Empty, reader.GetString(0));
                Assert.Equal(string.Empty, reader.GetString(1));
                Assert.Equal(string.Empty, reader.GetString(2));
                Assert.Equal(string.Empty, reader.GetString(3));
                Assert.Equal(string.Empty, reader.GetString(4));
            }
        }
        finally
        {
            await using var conn = await _fixture.OpenMigratorConnectionAsync();
            var allLeadIds = createdTempLeadIds.Append(leadAId).Append(leadBId).ToArray();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM crm.crm_leads WHERE id = ANY(@leadIds);
                DELETE FROM entitlements.invoice_line_items WHERE id IN (@liA, @liB);
                DELETE FROM entitlements.invoices WHERE id IN (@invA, @invB);
                DELETE FROM identity.admins WHERE id IN (@aA, @aB, @aP);
                DELETE FROM identity.tenants WHERE id IN (@tA, @tB);
                """;
            cmd.Parameters.AddWithValue("leadIds", allLeadIds);
            cmd.Parameters.AddWithValue("liA", lineItemAId);
            cmd.Parameters.AddWithValue("liB", lineItemBId);
            cmd.Parameters.AddWithValue("invA", invoiceAId);
            cmd.Parameters.AddWithValue("invB", invoiceBId);
            cmd.Parameters.AddWithValue("aA", adminAId);
            cmd.Parameters.AddWithValue("aB", adminBId);
            cmd.Parameters.AddWithValue("aP", adminPlatformId);
            cmd.Parameters.AddWithValue("tA", tenantA);
            cmd.Parameters.AddWithValue("tB", tenantB);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
