using Finance.Domain.Entities;
using Finance.Infrastructure;
using Finance.Infrastructure.Persistence;

namespace Finance.Application.Tests.Persistence;

public sealed class JournalEntryModelTests
{
    public static IEnumerable<object[]> Providers()
    {
        yield return ["PostgreSql", (Func<FinanceDbContext>)(() => new PostgreSqlFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["SqlServer", (Func<FinanceDbContext>)(() => new SqlServerFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["Oracle", (Func<FinanceDbContext>)(() => new OracleFinanceDbContextFactory().CreateDbContext([]))];
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void JournalModelConfiguresTenantConcurrencyPrecisionAndUniqueIndexes(
        string _,
        Func<FinanceDbContext> factory
    )
    {
        using var context = factory();
        var header = context.Model.FindEntityType(typeof(JournalEntry));
        Assert.NotNull(header);
        Assert.False(header.FindProperty(nameof(JournalEntry.TenantId))!.IsNullable);
        Assert.True(header.FindProperty(nameof(JournalEntry.Version))!.IsConcurrencyToken);
        Assert.Equal(18, header.FindProperty(nameof(JournalEntry.TotalDebit))!.GetPrecision());
        Assert.Equal(4, header.FindProperty(nameof(JournalEntry.TotalDebit))!.GetScale());
        Assert.Contains(
            header.GetIndexes(),
            index =>
                index.IsUnique
                && index
                    .Properties.Select(p => p.Name)
                    .SequenceEqual([
                        nameof(JournalEntry.TenantId),
                        nameof(JournalEntry.LegalEntityId),
                        nameof(JournalEntry.EntryNumber),
                    ])
        );

        var line = context.Model.FindEntityType(typeof(JournalEntryLine));
        Assert.NotNull(line);
        Assert.False(line.FindProperty(nameof(JournalEntryLine.TenantId))!.IsNullable);
        Assert.True(line.FindProperty(nameof(JournalEntryLine.Version))!.IsConcurrencyToken);
        Assert.Equal(18, line.FindProperty(nameof(JournalEntryLine.DebitAmount))!.GetPrecision());
        Assert.Equal(4, line.FindProperty(nameof(JournalEntryLine.CreditAmount))!.GetScale());
        Assert.Contains(
            line.GetIndexes(),
            index =>
                index.IsUnique
                && index
                    .Properties.Select(p => p.Name)
                    .SequenceEqual([
                        nameof(JournalEntryLine.TenantId),
                        nameof(JournalEntryLine.JournalEntryId),
                        nameof(JournalEntryLine.LineNumber),
                    ])
        );
    }
}
