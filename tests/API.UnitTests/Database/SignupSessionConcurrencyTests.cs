using System.Data.Common;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;

namespace API.UnitTests.Database;

public sealed class SignupSessionConcurrencyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PostgreSqlWritesFreshTokensAndKeepsOriginalForComparison(
        bool asyncSave,
        bool explicitAccept
    )
    {
        await using var context = CreateContext(new SuppressSave());
        var session = SignupSession.Create(sessionRef: "unused");
        var entry = context.SignupSessions.Add(session);
        var version = entry.Property(x => x.RowVersion);
        Assert.True(version.Metadata.IsConcurrencyToken);
        Assert.False(version.Metadata.IsNullable);
        Assert.Equal(ValueGenerated.Never, version.Metadata.ValueGenerated);
        Assert.Equal(PropertySaveBehavior.Save, version.Metadata.GetBeforeSaveBehavior());
        Assert.Equal(PropertySaveBehavior.Save, version.Metadata.GetAfterSaveBehavior());

        await Save();
        var first = session.RowVersion.ToArray();
        Assert.Equal(16, first.Length);
        context.ChangeTracker.AcceptAllChanges();

        await Save();
        Assert.Equal(first, session.RowVersion);

        session.DefaultLocale = "ar";
        await Save();
        Assert.True(version.IsModified);
        Assert.Equal(first, version.OriginalValue);
        Assert.Equal(16, session.RowVersion.Length);
        Assert.NotEqual(first, session.RowVersion);
        var second = session.RowVersion.ToArray();
        context.ChangeTracker.AcceptAllChanges();

        context.SignupSessions.Remove(session);
        await Save();
        Assert.Equal(EntityState.Modified, entry.State);
        Assert.True(session.IsDeleted);
        Assert.NotNull(session.DeletedAt);
        Assert.True(version.IsModified);
        Assert.Equal(second, version.OriginalValue);
        Assert.Equal(16, session.RowVersion.Length);
        Assert.NotEqual(second, session.RowVersion);

        async Task Save()
        {
            if (asyncSave)
            {
                if (explicitAccept)
                    await context.SaveChangesAsync(false);
                else
                    await context.SaveChangesAsync();
            }
            else if (explicitAccept)
                context.SaveChanges(false);
            else
                context.SaveChanges();
        }
    }

    [Fact]
    public async Task AtomicConsumeWritesVersionAlongsideStatusAndUsedAt()
    {
        var capture = new CaptureUpdate();
        await using var context = CreateContext(new SuppressOpen(), capture);
        var repository = new SignupSessionRepository(context);

        Assert.Null(await repository.AtomicConsumeAsync("unused"));

        var command = Assert.Single(capture.Updates);
        var parts = command.Split("WHERE", StringSplitOptions.None);
        Assert.Equal(2, parts.Length);
        Assert.Contains("status =", parts[0]);
        Assert.Contains("used_at =", parts[0]);
        Assert.Contains("row_version =", parts[0]);
        Assert.Contains("tenant_id", parts[1]);
        Assert.Contains(" AND NOT (s.is_deleted) AND ", parts[1]);
        Assert.Contains($" AND s.status = {(int)SignupSessionStatus.Active} AND ", parts[1]);
        Assert.Contains("used_at IS NULL", parts[1]);
        Assert.Contains("expires_at >", parts[1]);
    }

    [Fact]
    public void OtherProvidersKeepTheirStoreGeneratedTokens()
    {
        using var sqlServer = new SqlServerIdentityDbContext(
            new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlServer().Options,
            new DatabaseOptions { Provider = "SqlServer" }
        );
        using var oracle = new OracleIdentityDbContext(
            new DbContextOptionsBuilder<OracleIdentityDbContext>().UseOracle().Options,
            new DatabaseOptions { Provider = "Oracle" }
        );

        foreach (var context in new IdentityDbContext[] { sqlServer, oracle })
        {
            var version = context
                .Model.FindEntityType(typeof(SignupSession))!
                .FindProperty(nameof(SignupSession.RowVersion))!;
            Assert.True(version.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, version.ValueGenerated);
            Assert.Equal(PropertySaveBehavior.Ignore, version.GetBeforeSaveBehavior());
            Assert.Equal(PropertySaveBehavior.Ignore, version.GetAfterSaveBehavior());
        }
    }

    private static PostgreSqlIdentityDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                .UseNpgsql(new NpgsqlConnection(), contextOwnsConnection: true)
                .AddInterceptors(interceptors)
                .Options,
            new DatabaseOptions { Provider = "PostgreSql" }
        );

    private sealed class SuppressSave : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result
        ) => InterceptionResult<int>.SuppressWithResult(0);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }

    private sealed class SuppressOpen : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureUpdate : DbCommandInterceptor
    {
        public List<string> Updates { get; } = [];

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            Updates.Add(command.CommandText);
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
        }
    }
}
