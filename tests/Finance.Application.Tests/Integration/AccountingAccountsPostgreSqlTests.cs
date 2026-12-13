using Core.Infrastructure.Database;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Repositories;
using OrganizationCore.Infrastructure.Services;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Integration;

/// <summary>Persistence tests for a separately provisioned, disposable local PostgreSQL cluster.</summary>
public sealed class AccountingAccountsPostgreSqlTests
{
    private static string Connection()
    {
        var raw = Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")
            ?? throw new InvalidOperationException("Isolated Finance PostgreSQL connection is required.");
        var parsed = new NpgsqlConnectionStringBuilder(raw);
        if (parsed.Host != "127.0.0.1" || parsed.Port != 55439 || parsed.Database != "postgres" || parsed.Username != "scripe_test")
            throw new InvalidOperationException("The Finance integration tests require the dedicated local scratch cluster.");
        return raw;
    }

    private static PostgreSqlFinanceDbContext Context(Guid tenant, params IInterceptor[] interceptors)
    {
        var connection = Connection();
        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>().UseNpgsql(connection).AddInterceptors(interceptors).Options;
        return new PostgreSqlFinanceDbContext(options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connection },
            FakeCurrentUser.Authenticated().ForTenant(tenant));
    }

    private static AccountingAccount Account(Guid tenant, Guid legal, string code, Guid? parent = null) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legal, Code = code,
        NameEn = "Cash", NameAr = "نقدية", AccountType = 1, NormalBalance = 1,
        IsActive = true, IsPostable = parent.HasValue, ParentAccountId = parent,
    };

    [FinanceIsolatedPostgresFact]
    public async Task PersistsAndFiltersAccountsByTenantEntityAndHierarchy()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var legalA = Guid.NewGuid();
        var legalB = Guid.NewGuid();
        var root = Account(tenantA, legalA, "1000");
        var child = Account(tenantA, legalA, "1010", root.Id);
        await using (var write = Context(tenantA))
        {
            write.AccountingAccounts.AddRange(root, child, Account(tenantA, legalB, "2000"));
            await write.SaveChangesAsync();
        }
        await using (var other = Context(tenantB))
        {
            other.AccountingAccounts.Add(Account(tenantB, legalA, "3000"));
            await other.SaveChangesAsync();
        }
        await using var read = Context(tenantA);
        var repository = new AccountingAccountRepository(read);
        var (roots, rootCount) = await repository.GetPagedAsync(tenantA, legalA, 1, 20, rootsOnly: true);
        var (children, childCount) = await repository.GetPagedAsync(tenantA, legalA, 1, 20, parentAccountId: root.Id, isPostable: true);
        Assert.Equal(1, rootCount);
        Assert.Equal(root.Id, Assert.Single(roots).Id);
        Assert.Equal(1, childCount);
        Assert.Equal(child.Id, Assert.Single(children).Id);
    }

    [FinanceIsolatedPostgresFact]
    public async Task TreeGuardRejectsConcurrentHierarchyWrites()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        await using (var seed = Context(tenant))
        {
            seed.AccountingTreeGuards.Add(new AccountingTreeGuard { Id = Guid.NewGuid(), TenantId = tenant, LegalEntityId = legal });
            await seed.SaveChangesAsync();
        }
        await using var first = Context(tenant);
        await using var second = Context(tenant);
        await new AccountingAccountRepository(first).TouchTreeGuardAsync(tenant, legal);
        await new AccountingAccountRepository(second).TouchTreeGuardAsync(tenant, legal);
        first.AccountingAccounts.Add(Account(tenant, legal, "1000"));
        second.AccountingAccounts.Add(Account(tenant, legal, "2000"));
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var read = Context(tenant);
        var (items, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenant, legal, 1, 20);
        Assert.Equal(1, count);
        Assert.Equal("1000", Assert.Single(items).Code);
    }

    [FinanceIsolatedPostgresFact]
    public async Task DatabaseRejectsDuplicateCodeWithinLegalEntityButAllowsAnotherEntity()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        await using (var first = Context(tenant))
        {
            first.AccountingAccounts.Add(Account(tenant, legal, "1000"));
            await first.SaveChangesAsync();
        }
        await using (var otherEntity = Context(tenant))
        {
            otherEntity.AccountingAccounts.Add(Account(tenant, Guid.NewGuid(), "1000"));
            await otherEntity.SaveChangesAsync();
        }
        await using var duplicate = Context(tenant);
        duplicate.AccountingAccounts.Add(Account(tenant, legal, "1000"));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
    }

    [FinanceIsolatedPostgresFact]
    public async Task CreateHandlerPersistsAccountAndRejectsDuplicateCode()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var user = FakeCurrentUser.Authenticated().ForTenant(tenant).WithPermissions("finance.accounts.create");
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Company", true))));
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("legal").Returns(legal);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var command = new CreateAccountingAccountCommand("1000", "Cash", "نقدية", "legal", null, 1, 1, true);

        await using (var write = Context(tenant))
        {
            var handler = new CreateAccountingAccountCommandHandler(new AccountingAccountRepository(write), ids,
                new FinanceUnitOfWork(write), Substitute.For<ILocalizer>(), user, legalReader,
                new FinanceOperationalScopeGuard(user, scope));
            var created = await handler.Handle(command, CancellationToken.None);
            var duplicate = await handler.Handle(command, CancellationToken.None);
            Assert.True(created.IsSuccess);
            Assert.True(duplicate.IsFailure);
        }
        await using var read = Context(tenant);
        var (items, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenant, legal, 1, 20);
        Assert.Equal(1, count);
        Assert.Equal("نقدية", Assert.Single(items).NameAr);
    }

    [FinanceIsolatedPostgresFact]
    public async Task AccountChangesProduceTransactionalAuditEvents()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var actor = FakeCurrentUser.Authenticated().ForTenant(tenant);
        using var services = new ServiceCollection().AddSingleton<ICurrentUser>(actor).BuildServiceProvider();
        var interceptor = new AuditableEntityInterceptor(services.GetRequiredService<IServiceScopeFactory>());
        var account = Account(tenant, legal, "1000");
        await using (var write = Context(tenant, interceptor))
        {
            write.AccountingAccounts.Add(account);
            await write.SaveChangesAsync();
            account.NameEn = "Petty cash";
            await write.SaveChangesAsync();
        }
        await using var read = Context(tenant);
        var accountId = account.Id.ToString();
        var messages = await read.Set<OutboxMessage>().AsNoTracking()
            .Where(message => message.Content.Contains(accountId)).ToListAsync();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, message => Assert.Contains(tenant.ToString(), message.Content));
        Assert.All(messages, message => Assert.Contains(actor.Id!.Value.ToString(), message.Content));
        Assert.Contains(messages, message => message.Content.Contains("Petty cash"));
    }

    [FinanceIsolatedPostgresFact]
    public async Task UpdateHandlerPersistsDeactivationAndRejectsStaleVersion()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var account = Account(tenant, legal, "1000");
        await using (var seed = Context(tenant))
        {
            seed.AccountingAccounts.Add(account);
            await seed.SaveChangesAsync();
        }
        var user = FakeCurrentUser.Authenticated().ForTenant(tenant).WithPermissions("finance.accounts.update");
        var legalReader = Substitute.For<ILegalEntityReader>();
        legalReader.GetByIdAsync(tenant, legal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legal, tenant, "Company", true))));
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("legal").Returns(legal);
        ids.TryDecrypt("account").Returns(account.Id);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        var command = new UpdateAccountingAccountCommand("account", "1000", "Petty cash", "نقدية", "legal", null, 1, 1, true, false, 1);
        await using (var write = Context(tenant))
        {
            var handler = new UpdateAccountingAccountCommandHandler(new AccountingAccountRepository(write), ids,
                new FinanceUnitOfWork(write), Substitute.For<ILocalizer>(), user, legalReader,
                new FinanceOperationalScopeGuard(user, scope));
            Assert.True((await handler.Handle(command, CancellationToken.None)).IsSuccess);
            Assert.True((await handler.Handle(command, CancellationToken.None)).IsFailure);
        }
        await using var read = Context(tenant);
        var actual = await read.AccountingAccounts.AsNoTracking().SingleAsync(item => item.Id == account.Id);
        Assert.Equal("Petty cash", actual.NameEn);
        Assert.False(actual.IsActive);
        Assert.Equal(2, actual.Version);
    }

    [FinanceIsolatedPostgresFact]
    public async Task UnauthorizedCreateCannotPersistAnAccount()
    {
        var tenant = Guid.NewGuid();
        var legal = Guid.NewGuid();
        var user = FakeCurrentUser.Authenticated().ForTenant(tenant);
        var reader = Substitute.For<ILegalEntityReader>();
        var ids = Substitute.For<IIdEncryptionService>();
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        await using (var write = Context(tenant))
        {
            var handler = new CreateAccountingAccountCommandHandler(new AccountingAccountRepository(write), ids,
                new FinanceUnitOfWork(write), Substitute.For<ILocalizer>(), user, reader,
                new FinanceOperationalScopeGuard(user, scope));
            var result = await handler.Handle(new CreateAccountingAccountCommand("1000", "Cash", "نقدية", "legal", null, 1, 1, true), CancellationToken.None);
            Assert.True(result.IsFailure);
        }
        await using var read = Context(tenant);
        var (_, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenant, legal, 1, 20);
        Assert.Equal(0, count);
        await reader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
    }

    [FinanceIsolatedPostgresFact]
    public async Task ForeignLegalEntityCannotBeUsedToCreateAnAccount()
    {
        var tenant = Guid.NewGuid();
        var foreignLegal = Guid.NewGuid();
        var user = FakeCurrentUser.Authenticated().ForTenant(tenant).WithPermissions("finance.accounts.create");
        var reader = Substitute.For<ILegalEntityReader>();
        reader.GetByIdAsync(tenant, foreignLegal, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<LegalEntitySummary>>(Error.NotFound(ErrorCodes.NotFound, "Not found")));
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("foreign").Returns(foreignLegal);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenant, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        await using (var write = Context(tenant))
        {
            var handler = new CreateAccountingAccountCommandHandler(new AccountingAccountRepository(write), ids,
                new FinanceUnitOfWork(write), Substitute.For<ILocalizer>(), user, reader,
                new FinanceOperationalScopeGuard(user, scope));
            var result = await handler.Handle(new CreateAccountingAccountCommand("1000", "Cash", "نقدية", "foreign", null, 1, 1, true), CancellationToken.None);
            Assert.True(result.IsFailure);
        }
        await using var read = Context(tenant);
        var (_, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenant, foreignLegal, 1, 20);
        Assert.Equal(0, count);
    }

    [FinanceIsolatedPostgresFact]
    public async Task CreateHandlerUsesRealOrganizationReaderToRejectAnotherTenantsEntity()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var ownLegal = Guid.NewGuid();
        var foreignLegal = Guid.NewGuid();
        var inactiveLegal = Guid.NewGuid();
        var connection = Connection();
        PostgreSqlOrganizationCoreDbContext OrgContext(Guid tenant) => new(
            new DbContextOptionsBuilder<PostgreSqlOrganizationCoreDbContext>().UseNpgsql(connection).Options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = connection },
            FakeCurrentUser.Authenticated().ForTenant(tenant));
        await using (var seedA = OrgContext(tenantA))
        {
            seedA.LegalEntities.AddRange(
                new LegalEntity { Id = ownLegal, TenantId = tenantA, Name = "A", Country = "EG", IsActive = true },
                new LegalEntity { Id = inactiveLegal, TenantId = tenantA, Name = "Inactive", Country = "EG", IsActive = false });
            await seedA.SaveChangesAsync();
        }
        await using (var seedB = OrgContext(tenantB))
        {
            seedB.LegalEntities.Add(new LegalEntity { Id = foreignLegal, TenantId = tenantB, Name = "B", Country = "EG", IsActive = true });
            await seedB.SaveChangesAsync();
        }
        var user = FakeCurrentUser.Authenticated().ForTenant(tenantA).WithPermissions("finance.accounts.create");
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("own").Returns(ownLegal);
        ids.TryDecrypt("foreign").Returns(foreignLegal);
        ids.TryDecrypt("inactive").Returns(inactiveLegal);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        await using var organization = OrgContext(tenantA);
        await using var finance = Context(tenantA);
        var handler = new CreateAccountingAccountCommandHandler(new AccountingAccountRepository(finance), ids,
            new FinanceUnitOfWork(finance), Substitute.For<ILocalizer>(), user,
            new LegalEntityReader(new LegalEntityRepository(organization)), new FinanceOperationalScopeGuard(user, scope));

        var accepted = await handler.Handle(new CreateAccountingAccountCommand("1000", "Cash", "نقدية", "own", null, 1, 1, true), CancellationToken.None);
        var rejected = await handler.Handle(new CreateAccountingAccountCommand("2000", "Cash", "نقدية", "foreign", null, 1, 1, true), CancellationToken.None);
        var inactive = await handler.Handle(new CreateAccountingAccountCommand("3000", "Cash", "نقدية", "inactive", null, 1, 1, true), CancellationToken.None);

        Assert.True(accepted.IsSuccess);
        Assert.True(rejected.IsFailure);
        Assert.True(inactive.IsFailure);
        await using var read = Context(tenantA);
        var (ownAccounts, count) = await new AccountingAccountRepository(read).GetPagedAsync(tenantA, ownLegal, 1, 20);
        Assert.Equal(1, count);
        Assert.Equal("1000", Assert.Single(ownAccounts).Code);
        Assert.Equal(0, (await new AccountingAccountRepository(read).GetPagedAsync(tenantA, foreignLegal, 1, 20)).TotalCount);
    }
}

public sealed class FinanceIsolatedPostgresFactAttribute : FactAttribute
{
    public FinanceIsolatedPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCRIPE_FINANCE_ISOLATED_POSTGRESQL")))
            Skip = "Set SCRIPE_FINANCE_ISOLATED_POSTGRESQL for the dedicated disposable local cluster.";
    }
}
