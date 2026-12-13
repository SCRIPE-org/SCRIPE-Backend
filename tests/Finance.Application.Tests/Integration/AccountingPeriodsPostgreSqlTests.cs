using Core.Infrastructure.Database;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for accounting periods on the isolated PostgreSQL cluster.</summary>
public sealed class AccountingPeriodsPostgreSqlTests
{
    private static PostgreSqlFinanceDbContext Context(Guid tenant)
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")
            ?? throw new InvalidOperationException("Isolated Finance PostgreSQL connection is required.");
        var parsed = new NpgsqlConnectionStringBuilder(raw);
        if (parsed.Host != "127.0.0.1" || parsed.Port != 55439 || parsed.Database != "postgres" || parsed.Username != "scripe_test")
            throw new InvalidOperationException("The Finance integration tests require the dedicated local scratch cluster.");
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>().UseNpgsql(raw).Options;
        return new PostgreSqlFinanceDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = raw },
            FakeCurrentUser.Authenticated().ForTenant(tenant)
        );
    }

    [FinanceIsolatedPostgresFact]
    public async Task PersistsPeriodsEnforcesTenantIsolationOverlapAndUniqueCode()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var legalA = Guid.NewGuid();
        var p1 = new AccountingPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            LegalEntityId = legalA,
            Code = "2026-01",
            NameEn = "January 2026",
            NameAr = "يناير ٢٠٢٦",
            FiscalYear = 2026,
            PeriodNumber = 1,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31),
            Status = AccountingPeriodStatus.Open,
        };

        try
        {
            await using (var write = Context(tenantA))
            {
                write.AccountingPeriods.Add(p1);
                await write.SaveChangesAsync();
            }

            await using (var readA = Context(tenantA))
            {
                var repo = new AccountingPeriodRepository(readA);
                var (items, count) = await repo.GetPagedAsync(tenantA, legalA, 1, 20, "يناير", 2026, AccountingPeriodStatus.Open);
                Assert.Equal(1, count);
                Assert.Equal("يناير ٢٠٢٦", items[0].NameAr);
                Assert.True(await repo.HasOverlappingDatesAsync(tenantA, legalA, new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 15)));
            }

            await using (var readB = Context(tenantB))
            {
                Assert.Null(await readB.AccountingPeriods.SingleOrDefaultAsync(x => x.Id == p1.Id));
            }

            await using (var dup = Context(tenantA))
            {
                dup.AccountingPeriods.Add(new AccountingPeriod
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    LegalEntityId = legalA,
                    Code = "2026-01",
                    NameEn = "Dup",
                    NameAr = "مكرر",
                    FiscalYear = 2026,
                    PeriodNumber = 2,
                    StartDate = new DateOnly(2026, 2, 1),
                    EndDate = new DateOnly(2026, 2, 28),
                });
                var ex = await Assert.ThrowsAsync<DbUpdateException>(() => dup.SaveChangesAsync());
                var uow = new FinanceUnitOfWork(dup);
                Assert.True(uow.IsUniqueConstraintViolation(ex, Finance.Application.Abstractions.FinanceUniqueConstraint.AccountingPeriodCode));
            }
        }
        finally
        {
            await using var cleanup = Context(tenantA);
            await cleanup.AccountingPeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenantA || x.TenantId == tenantB).ExecuteDeleteAsync();
        }
    }
}
