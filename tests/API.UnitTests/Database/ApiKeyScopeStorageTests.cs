using Core.Infrastructure.Database;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace API.UnitTests.Database;

public sealed class ApiKeyScopeStorageTests
{
    [Fact]
    public void EmptyGrantsRemainNonNullAndNonActionableInKeyAndHistory()
    {
        using var oracle = new OracleIntegrationsDbContext(
            new DbContextOptionsBuilder<OracleIntegrationsDbContext>().UseOracle().Options,
            new DatabaseOptions { Provider = "Oracle" }
        );
        using var sql = new SqlServerIntegrationsDbContext(
            new DbContextOptionsBuilder<SqlServerIntegrationsDbContext>().UseSqlServer().Options,
            new DatabaseOptions { Provider = "SqlServer" }
        );
        using var postgres = new PostgreSqlIntegrationsDbContext(
            new DbContextOptionsBuilder<PostgreSqlIntegrationsDbContext>().UseNpgsql().Options,
            new DatabaseOptions { Provider = "PostgreSql" }
        );

        foreach (var db in new IntegrationsDbContext[] { sql, postgres, oracle })
        {
            var scopes = db.Model.FindEntityType(typeof(ApiKey))!.FindProperty(nameof(ApiKey.Scopes))!;
            Assert.True(scopes.IsConcurrencyToken);
            var log = db.Model.FindEntityType(typeof(ApiKeyScopeChangeLog))!;
            var before = log.FindProperty(nameof(ApiKeyScopeChangeLog.PreviousScopes))!;
            var after = log.FindProperty(nameof(ApiKeyScopeChangeLog.NewScopes))!;
            foreach (var field in new[] { scopes, before, after })
            {
                Assert.False(field.IsNullable);
                var converter = field.GetTypeMapping().Converter;
                var stored = converter is null ? "" : Assert.IsType<string>(converter.ConvertToProvider(""));
                if (db == oracle)
                    Assert.NotEmpty(stored);
                else
                    Assert.Empty(stored);

                const StringSplitOptions options =
                    StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;
                Assert.Empty(stored.Split(',', options));
                if (converter is null)
                    continue;

                Assert.Equal("", converter.ConvertFromProvider(stored));
                const string grant = "apikeys.view,webhooks.view";
                Assert.Equal(grant, converter.ConvertToProvider(grant));
                Assert.Equal(grant, converter.ConvertFromProvider(grant));
            }
        }
    }
}
