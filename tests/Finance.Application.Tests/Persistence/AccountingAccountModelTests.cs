using Finance.Domain.Entities;
using Finance.Infrastructure;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Tests.Persistence;

public sealed class AccountingAccountModelTests
{
    public static IEnumerable<object[]> Providers()
    {
        yield return ["PostgreSql", (Func<FinanceDbContext>)(() => new PostgreSqlFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["SqlServer", (Func<FinanceDbContext>)(() => new SqlServerFinanceDbContextFactory().CreateDbContext([]))];
        yield return ["Oracle", (Func<FinanceDbContext>)(() => new OracleFinanceDbContextFactory().CreateDbContext([]))];
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void AccountModelRequiresTenantAndScopedUniqueCode(string _, Func<FinanceDbContext> factory)
    {
        using var context = factory();
        var entity = context.Model.FindEntityType(typeof(AccountingAccount));
        Assert.NotNull(entity);
        Assert.False(entity.FindProperty(nameof(AccountingAccount.TenantId))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(AccountingAccount.Version))!.IsConcurrencyToken);
        Assert.Contains(entity.GetIndexes(), index => index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(
            [nameof(AccountingAccount.TenantId), nameof(AccountingAccount.LegalEntityId), nameof(AccountingAccount.Code)]));

        var guard = context.Model.FindEntityType(typeof(AccountingTreeGuard));
        Assert.NotNull(guard);
        Assert.False(guard.FindProperty(nameof(AccountingTreeGuard.TenantId))!.IsNullable);
        Assert.True(guard.FindProperty(nameof(AccountingTreeGuard.Version))!.IsConcurrencyToken);
        Assert.Contains(guard.GetIndexes(), index => index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(
            [nameof(AccountingTreeGuard.TenantId), nameof(AccountingTreeGuard.LegalEntityId)]));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void DiscardTreeGuardRestoresTrackedVersionWithoutDiscardingOtherChanges(string _, Func<FinanceDbContext> factory)
    {
        using var context = factory();
        var tenant = Guid.NewGuid();
        var legalEntity = Guid.NewGuid();
        var guard = new AccountingTreeGuard { Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legalEntity, Version = 3 };
        context.Attach(guard);
        guard.Version++;
        var account = new AccountingAccount { Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legalEntity };
        context.Add(account);

        new AccountingAccountRepository(context).DiscardTreeGuard(tenant, legalEntity);

        Assert.Equal(3, guard.Version);
        Assert.Equal(EntityState.Unchanged, context.Entry(guard).State);
        Assert.Equal(EntityState.Added, context.Entry(account).State);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public void DiscardTreeGuardDetachesNewGuard(string _, Func<FinanceDbContext> factory)
    {
        using var context = factory();
        var tenant = Guid.NewGuid();
        var legalEntity = Guid.NewGuid();
        var guard = new AccountingTreeGuard { Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legalEntity };
        context.Add(guard);

        new AccountingAccountRepository(context).DiscardTreeGuard(tenant, legalEntity);

        Assert.Equal(EntityState.Detached, context.Entry(guard).State);
    }
}
