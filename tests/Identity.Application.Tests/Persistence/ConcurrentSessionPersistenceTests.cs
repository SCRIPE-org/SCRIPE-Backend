using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

public sealed class ConcurrentSessionPersistenceTests
{
    [Fact]
    public async Task Parallel_admin_session_stamps_do_not_dirty_stale_login_aggregates()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var options = CreateOptions(connection);
        var currentUser = Substitute.For<ICurrentUser>();

        await using (var seed = CreateContext(options, currentUser))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(new Tenant { Id = tenantId, Name = "Session Tenant", Code = "SESSION" });
            seed.Admins.Add(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "parallel-admin",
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
        var firstRepository = new AdminRepository(first, currentUser);
        var secondRepository = new AdminRepository(second, currentUser);

        var firstLoaded = await firstRepository.GetByUsernameOrEmailAsync("parallel-admin");
        var secondLoaded = await secondRepository.GetByUsernameOrEmailAsync("parallel-admin");
        firstLoaded.Should().NotBeNull();
        secondLoaded.Should().NotBeNull();

        var firstStamp = DateTime.UtcNow.AddSeconds(-1);
        var secondStamp = DateTime.UtcNow;
        await firstRepository.RecordSuccessfulSessionAsync(
            adminId,
            firstStamp,
            recordLoginActivity: true,
            markPasswordExpired: false
        );
        await secondRepository.RecordSuccessfulSessionAsync(
            adminId,
            secondStamp,
            recordLoginActivity: true,
            markPasswordExpired: false
        );

        first.RefreshTokens.Add(NewAdminRefreshToken(adminId, tenantId, "first-session"));
        second.RefreshTokens.Add(NewAdminRefreshToken(adminId, tenantId, "second-session"));

        await first.SaveChangesAsync();
        await second.SaveChangesAsync();

        first.Entry(firstLoaded!).State.Should().Be(EntityState.Unchanged);
        second.Entry(secondLoaded!).State.Should().Be(EntityState.Unchanged);

        await using var verify = CreateContext(options, currentUser);
        var persisted = await verify
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(a => a.Id == adminId);
        persisted.LastLoginAt.Should().Be(secondStamp);
        persisted.FailedLoginAttempts.Should().Be(0);
        persisted.LockoutEnd.Should().BeNull();
        (
            await verify
                .RefreshTokens.IgnoreQueryFilters()
                .CountAsync(t => t.AdminId == adminId)
        )
            .Should()
            .Be(2);
    }

    [Fact]
    public async Task User_password_expiry_stamp_preserves_login_activity_semantics()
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
            seed.Tenants.Add(new Tenant { Id = tenantId, Name = "User Tenant", Code = "USER" });
            seed.Users.Add(
                new User
                {
                    Id = userId,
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
                .Users.IgnoreQueryFilters()
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(u => u.LastLoginAt, originalLogin)
                );
        }

        await using (var passwordExpiry = CreateContext(options, currentUser))
        {
            var repository = new UserRepository(passwordExpiry);
            await repository.RecordSuccessfulSessionAsync(
                userId,
                DateTime.UtcNow,
                recordLoginActivity: false,
                markPasswordExpired: true
            );
        }

        await using var verify = CreateContext(options, currentUser);
        var persisted = await verify
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(u => u.Id == userId);
        persisted.MustChangePassword.Should().BeTrue();
        persisted.LastLoginAt.Should().Be(originalLogin);
        persisted.FailedLoginAttempts.Should().Be(3);
    }

    private static DbContextOptions<SqlServerIdentityDbContext> CreateOptions(
        SqliteConnection connection
    ) =>
        new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connection)
            .Options;

    private static SqlServerIdentityDbContext CreateContext(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser
    ) => new(options, new DatabaseOptions { Provider = "SqlServer" }, currentUser);

    private static RefreshToken NewAdminRefreshToken(
        Guid adminId,
        Guid tenantId,
        string token
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = tenantId,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            AbsoluteExpiresAt = DateTime.UtcNow.AddDays(1),
        };
}
