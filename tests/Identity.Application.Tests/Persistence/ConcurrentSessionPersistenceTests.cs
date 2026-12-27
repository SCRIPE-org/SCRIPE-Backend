using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

public sealed class ConcurrentSessionPersistenceTests
{
    [Fact]
    public async Task Parallel_user_session_stamps_do_not_dirty_stale_login_aggregates()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var options = CreateOptions(connection);
        var currentUser = Substitute.For<ICurrentUser>();

        await using (var seed = CreateContext(options, currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Session Tenant",
                    Code = "SESSION",
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "parallel-user",
                    Email = "parallel-admin@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 2,
                    LockoutEnd = DateTime.UtcNow.AddMinutes(-1),
                }
            );
            await seed.SaveChangesAsync();
        }

        await using var first = CreateContext(options, currentUser);
        await using var second = CreateContext(options, currentUser);
        var firstRepository = new UserRepository(first, currentUser);
        var secondRepository = new UserRepository(second, currentUser);

        var firstLoaded = await firstRepository.GetByUsernameOrEmailAsync("parallel-user");
        var secondLoaded = await secondRepository.GetByUsernameOrEmailAsync("parallel-user");
        firstLoaded.Should().NotBeNull();
        secondLoaded.Should().NotBeNull();

        var firstStamp = DateTime.UtcNow.AddSeconds(-1);
        var secondStamp = DateTime.UtcNow;
        await firstRepository.RecordSuccessfulSessionAsync(
            userId,
            firstStamp,
            recordLoginActivity: true,
            markPasswordExpired: false
        );
        await secondRepository.RecordSuccessfulSessionAsync(
            userId,
            secondStamp,
            recordLoginActivity: true,
            markPasswordExpired: false
        );

        first.RefreshTokens.Add(NewUserRefreshToken(userId, tenantId, "first-session"));
        second.RefreshTokens.Add(NewUserRefreshToken(userId, tenantId, "second-session"));

        await first.SaveChangesAsync();
        await second.SaveChangesAsync();

        first.Entry(firstLoaded!).State.Should().Be(EntityState.Unchanged);
        second.Entry(secondLoaded!).State.Should().Be(EntityState.Unchanged);

        await using var verify = CreateContext(options, currentUser);
        var persisted = await verify
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.Id == userId);
        persisted.LastLoginAt.Should().Be(secondStamp);
        persisted.FailedLoginAttempts.Should().Be(0);
        persisted.LockoutEnd.Should().BeNull();
        (await verify.RefreshTokens.IgnoreQueryFilters().CountAsync(t => t.UserId == userId))
            .Should()
            .Be(2);
    }

    [Fact]
    public async Task User_password_expiry_stamp_preserves_login_activity_semantics()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();
        var options = CreateOptions(connection);
        var currentUser = Substitute.For<ICurrentUser>();

        await using (var seed = CreateContext(options, currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "User Tenant",
                    Code = "USER",
                }
            );
            seed.CustomerAccounts.Add(
                new CustomerAccount
                {
                    Id = customerAccountId,
                    TenantId = tenantId,
                    Username = "parallel-user",
                    Email = "parallel-user@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 3,
                }
            );
            await seed.SaveChangesAsync();
        }

        var originalLogin = DateTime.UtcNow.AddDays(-1);
        await using (var setOriginal = CreateContext(options, currentUser))
        {
            await setOriginal
                .CustomerAccounts.IgnoreQueryFilters()
                .Where(u => u.Id == customerAccountId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(u => u.LastLoginAt, originalLogin)
                );
        }

        await using (var passwordExpiry = CreateContext(options, currentUser))
        {
            var repository = new CustomerAccountRepository(passwordExpiry);
            await repository.RecordSuccessfulSessionAsync(
                customerAccountId,
                DateTime.UtcNow,
                recordLoginActivity: false,
                markPasswordExpired: true
            );
        }

        await using var verify = CreateContext(options, currentUser);
        var persisted = await verify
            .CustomerAccounts.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(u => u.Id == customerAccountId);
        persisted.MustChangePassword.Should().BeTrue();
        persisted.LastLoginAt.Should().Be(originalLogin);
        persisted.FailedLoginAttempts.Should().Be(3);
    }

    [Fact]
    public async Task RecordSuccessfulSession_WhenBothFlagsFalse_IsStrictNoOpForUserAndUser()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var customerAccountId = Guid.NewGuid();
        var options = CreateOptions(connection);
        var currentUser = Substitute.For<ICurrentUser>();
        var initialLogin = DateTime.UtcNow.AddDays(-2);
        var initialLockout = DateTime.UtcNow.AddMinutes(10);

        await using (var seed = CreateContext(options, currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "NoOp Tenant",
                    Code = "NOOP",
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "noop-user",
                    Email = "noop-admin@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    MustChangePassword = false,
                    LastLoginAt = initialLogin,
                    FailedLoginAttempts = 4,
                    LockoutEnd = initialLockout,
                }
            );
            seed.CustomerAccounts.Add(
                new CustomerAccount
                {
                    Id = customerAccountId,
                    TenantId = tenantId,
                    Username = "noop-user",
                    Email = "noop-user@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    MustChangePassword = false,
                    LastLoginAt = initialLogin,
                    FailedLoginAttempts = 2,
                    LockoutEnd = initialLockout,
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var act = CreateContext(options, currentUser))
        {
            await new UserRepository(act, currentUser).RecordSuccessfulSessionAsync(
                userId,
                DateTime.UtcNow,
                recordLoginActivity: false,
                markPasswordExpired: false
            );
            await new CustomerAccountRepository(act).RecordSuccessfulSessionAsync(
                customerAccountId,
                DateTime.UtcNow,
                recordLoginActivity: false,
                markPasswordExpired: false
            );
        }

        await using var verify = CreateContext(options, currentUser);
        var userRow = await verify
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.Id == userId);
        userRow.MustChangePassword.Should().BeFalse();
        userRow.LastLoginAt.Should().Be(initialLogin);
        userRow.FailedLoginAttempts.Should().Be(4);
        userRow.LockoutEnd.Should().Be(initialLockout);

        var customerAccountRow = await verify
            .CustomerAccounts.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(u => u.Id == customerAccountId);
        customerAccountRow.MustChangePassword.Should().BeFalse();
        customerAccountRow.LastLoginAt.Should().Be(initialLogin);
        customerAccountRow.FailedLoginAttempts.Should().Be(2);
        customerAccountRow.LockoutEnd.Should().Be(initialLockout);
    }

    [Fact]
    public async Task RecordSuccessfulSession_PreservesTrackedRowVersion_AndStampsModifiedAt()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var options = CreateOptions(connection);
        var currentUser = Substitute.For<ICurrentUser>();
        var stamp = DateTime.UtcNow;

        await using (var seed = CreateContext(options, currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "RowVer Tenant",
                    Code = "ROWV",
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "rowver-user",
                    Email = "rowver-admin@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    FirstName = "Before",
                }
            );
            await seed.SaveChangesAsync();
        }

        await using (var ctx = CreateContext(options, currentUser))
        {
            var repo = new UserRepository(ctx, currentUser);
            var trackedUser = await repo.GetByUsernameOrEmailAsync("rowver-user");
            trackedUser.Should().NotBeNull();

            await repo.RecordSuccessfulSessionAsync(
                userId,
                stamp,
                recordLoginActivity: true,
                markPasswordExpired: false
            );

            await using (var verifyStamp = CreateContext(options, currentUser))
            {
                var stamped = await verifyStamp
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .SingleAsync(a => a.Id == userId);
                stamped.ModifiedAt.Should().Be(stamp);
            }

            // Subsequent tracked update in the same context must not fail with DbUpdateConcurrencyException
            trackedUser!.FirstName = "After";
            await ctx.SaveChangesAsync();
        }

        await using var verify = CreateContext(options, currentUser);
        var persisted = await verify
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.Id == userId);
        persisted.FirstName.Should().Be("After");
        persisted.LastLoginAt.Should().Be(stamp);
        persisted.ModifiedAt.Should().NotBeNull();
        (persisted.ModifiedAt!.Value >= stamp).Should().BeTrue();
    }

    [Fact]
    public async Task NonRotationSessionStamp_RollsBackAtomically_WhenSaveChangesFails()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var priorLogin = DateTime.UtcNow.AddDays(-5);
        var priorLockout = DateTime.UtcNow.AddMinutes(30);
        var currentUser = Substitute.For<ICurrentUser>();

        await using (var seed = CreateContext(CreateOptions(connection), currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Tx Tenant",
                    Code = "TX01",
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "tx-user",
                    Email = "tx-admin@example.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 4,
                    LastLoginAt = priorLogin,
                    LockoutEnd = priorLockout,
                }
            );
            await seed.SaveChangesAsync();
        }

        var failingOptions = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new FailSaveChangesInterceptor())
            .Options;

        await using (var actCtx = CreateContext(failingOptions, currentUser))
        {
            var repo = new UserRepository(actCtx, currentUser);
            var uow = new IdentityUnitOfWork(actCtx);

            var act = async () =>
                await uow.ExecuteInTransactionAsync(
                    async txCt =>
                    {
                        actCtx.RefreshTokens.Add(
                            NewUserRefreshToken(userId, tenantId, "will-fail")
                        );
                        await repo.RecordSuccessfulSessionAsync(
                            userId,
                            DateTime.UtcNow,
                            recordLoginActivity: true,
                            markPasswordExpired: true,
                            ct: txCt
                        );
                        await uow.SaveChangesAsync(txCt);
                    },
                    CancellationToken.None
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        await using var verify = CreateContext(CreateOptions(connection), currentUser);
        var persisted = await verify
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.Id == userId);
        persisted.LastLoginAt.Should().Be(priorLogin);
        persisted.FailedLoginAttempts.Should().Be(4);
        persisted.LockoutEnd.Should().Be(priorLockout);
        persisted.MustChangePassword.Should().BeFalse();
        (await verify.RefreshTokens.IgnoreQueryFilters().CountAsync(t => t.UserId == userId))
            .Should()
            .Be(0);
    }

    private sealed class FailSaveChangesInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("Simulated RefreshToken persistence failure");
    }

    private static DbContextOptions<SqlServerIdentityDbContext> CreateOptions(
        SqliteConnection connection
    ) => new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlite(connection).Options;

    private static SqlServerIdentityDbContext CreateContext(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser
    ) => new(options, new DatabaseOptions { Provider = "SqlServer" }, currentUser);

    private static RefreshToken NewUserRefreshToken(Guid userId, Guid tenantId, string token) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            AbsoluteExpiresAt = DateTime.UtcNow.AddDays(1),
        };
}
