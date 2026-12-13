using Finance.Domain.Entities;
using Finance.Infrastructure;
using Finance.Infrastructure.Persistence;

namespace Finance.Application.Tests.Persistence;

public sealed class AccountingPeriodModelTests
{
    public static IEnumerable<object[]> Providers()
    {
        yield return ["PostgreSql", (Func<FinanceDbContext>)(() => new PostgreSqlFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["SqlServer", (Func<FinanceDbContext>)(() => new SqlServerFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["Oracle", (Func<FinanceDbContext>)(() => new OracleFinanceDbContextFactory().CreateDbContext([]))];
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void PeriodModelRequiresTenantConcurrencyAndScopedUniqueConstraints(string _, Func<FinanceDbContext> factory)
    {
        using var context = factory();
        var entity = context.Model.FindEntityType(typeof(AccountingPeriod));
        Assert.NotNull(entity);
        Assert.False(entity.FindProperty(nameof(AccountingPeriod.TenantId))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(AccountingPeriod.Version))!.IsConcurrencyToken);

        Assert.Contains(
            entity.GetIndexes(),
            index =>
                index.IsUnique
                && index
                    .Properties.Select(p => p.Name)
                    .SequenceEqual([
                        nameof(AccountingPeriod.TenantId),
                        nameof(AccountingPeriod.LegalEntityId),
                        nameof(AccountingPeriod.Code),
                    ])
        );

        Assert.Contains(
            entity.GetIndexes(),
            index =>
                index.IsUnique
                && index
                    .Properties.Select(p => p.Name)
                    .SequenceEqual([
                        nameof(AccountingPeriod.TenantId),
                        nameof(AccountingPeriod.LegalEntityId),
                        nameof(AccountingPeriod.FiscalYear),
                        nameof(AccountingPeriod.PeriodNumber),
                    ])
        );
    }
}
