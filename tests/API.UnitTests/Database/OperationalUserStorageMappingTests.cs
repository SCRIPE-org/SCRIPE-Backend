using Contacts.Domain.Entities;
using Contacts.Infrastructure.Persistence;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using OperationalUser = Identity.Domain.Entities.User;

namespace API.UnitTests.Database;

public sealed class OperationalUserStorageMappingTests
{
    [Theory]
    [InlineData(DatabaseProvider.SqlServer, "Users", "UserId", "LinkedUserId")]
    [InlineData(DatabaseProvider.Oracle, "USERS", "USER_ID", "LINKED_USER_ID")]
    [InlineData(DatabaseProvider.PostgreSql, "users", "user_id", "linked_user_id")]
    public void UsesOperationalUserTableAndColumns(
        DatabaseProvider provider,
        string userTable,
        string userId,
        string linkedUserId
    )
    {
        using var identity = CreateIdentityContext(provider);
        using var contacts = CreateContactsContext(provider);

        Assert.False(identity.Database.HasPendingModelChanges());
        Assert.False(contacts.Database.HasPendingModelChanges());
        var entity = identity.Model.FindEntityType(typeof(OperationalUser))!;
        Assert.Equal(userTable, entity.GetTableName());
        AssertColumn(
            identity,
            typeof(DeviceRegistration),
            nameof(DeviceRegistration.UserId),
            userId
        );
        AssertColumn(identity, typeof(ExternalLogin), nameof(ExternalLogin.UserId), userId);
        AssertColumn(identity, typeof(OtpCode), nameof(OtpCode.UserId), userId);
        AssertColumn(identity, typeof(RefreshToken), nameof(RefreshToken.UserId), userId);
        AssertColumn(contacts, typeof(Contact), nameof(Contact.LinkedUserId), linkedUserId);
    }

    [Theory]
    [InlineData(DatabaseProvider.SqlServer, "Admins", "Users")]
    [InlineData(DatabaseProvider.Oracle, "ADMINS", "USERS")]
    [InlineData(DatabaseProvider.PostgreSql, "admins", "users")]
    public void RenamesOperationalStorageInPlace(
        DatabaseProvider provider,
        string before,
        string after
    )
    {
        using var context = CustomerAccountSchemaMigrationTests.CreateRetainedIdentityContext(provider);
        var assembly = context.GetService<IMigrationsAssembly>();
        var ids = assembly.Migrations.Keys.ToList();
        var id = Assert.Single(
            ids,
            name => name.EndsWith("_PreserveOperationalUserIdentity", StringComparison.Ordinal)
        );
        var previous = ids[ids.IndexOf(id) - 1];
        var migration = assembly.CreateMigration(
            assembly.Migrations[id],
            context.Database.ProviderName!
        );
        var migrator = context.GetService<IMigrator>();

        CheckDirection(
            migration.UpOperations,
            migrator.GenerateScript(previous, id),
            before,
            after
        );
        CheckDirection(
            migration.DownOperations,
            migrator.GenerateScript(id, previous),
            after,
            before
        );

        void CheckDirection(
            IReadOnlyList<MigrationOperation> operations,
            string sql,
            string source,
            string target
        )
        {
            Assert.All(
                operations,
                operation =>
                    Assert.True(
                        operation
                            is RenameTableOperation
                                or RenameColumnOperation
                                or RenameIndexOperation
                                or SqlOperation
                    )
            );
            Assert.Equal(29, operations.OfType<RenameColumnOperation>().Count());
            Assert.Equal(
                provider == DatabaseProvider.Oracle ? 53 : 52,
                operations.OfType<RenameIndexOperation>().Count()
            );
            Assert.Equal(
                9,
                operations.Count(op =>
                    op is RenameTableOperation
                    || op is SqlOperation raw
                        && raw.Sql.Contains("ALTER TABLE ", StringComparison.Ordinal)
                        && raw.Sql.Contains(" RENAME TO ", StringComparison.Ordinal)
                )
            );
            Assert.Contains(
                provider switch
                {
                    DatabaseProvider.SqlServer =>
                        $"sp_rename N'[identity].[{source}]', N'{target}', 'OBJECT'",
                    DatabaseProvider.Oracle =>
                        $"ALTER TABLE \"IDENTITY\".\"{source}\" RENAME TO \"{target}\"",
                    _ => $"ALTER TABLE identity.{source} RENAME TO {target}",
                },
                sql
            );
            if (provider == DatabaseProvider.PostgreSql)
            {
                foreach (var op in operations.OfType<SqlOperation>())
                {
                    Assert.EndsWith(";", op.Sql.TrimEnd(), StringComparison.Ordinal);
                }
            }
            else if (provider == DatabaseProvider.SqlServer)
            {
                var guard = Assert.IsType<SqlOperation>(operations[0]);
                Assert.Contains(
                    "sys.security_predicates",
                    guard.Sql,
                    StringComparison.OrdinalIgnoreCase
                );
                Assert.Contains(
                    "s.is_schema_bound = 1",
                    guard.Sql,
                    StringComparison.OrdinalIgnoreCase
                );
                Assert.Contains(
                    "is_schema_bound_reference = 1",
                    guard.Sql,
                    StringComparison.OrdinalIgnoreCase
                );
            }
            else if (provider == DatabaseProvider.Oracle)
            {
                var guard = Assert.IsType<SqlOperation>(operations[0]);
                Assert.Contains("ALL_POLICIES", guard.Sql, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("'NOTIFICATION_PREFERENCES'", guard.Sql, StringComparison.Ordinal);
                Assert.Contains("'PASSWORD_HISTORIES'", guard.Sql, StringComparison.Ordinal);
                Assert.DoesNotContain(
                    "ENABLE = 'YES'",
                    guard.Sql,
                    StringComparison.OrdinalIgnoreCase
                );
                var pkIndexRenames = operations
                    .OfType<SqlOperation>()
                    .Count(op =>
                        op.Sql.Contains("ALTER INDEX \"IDENTITY\".\"PK_", StringComparison.Ordinal)
                    );
                Assert.Equal(9, pkIndexRenames);
            }
            if (source == before)
            {
                Assert.Contains(
                    "P02 principal cutover - fresh sign-in required",
                    sql,
                    StringComparison.Ordinal
                );
                if (provider == DatabaseProvider.PostgreSql)
                {
                    Assert.Contains(
                        "LOCK TABLE identity.refresh_tokens IN SHARE ROW EXCLUSIVE MODE;",
                        sql,
                        StringComparison.OrdinalIgnoreCase
                    );
                    Assert.Contains(
                        "row_security_active('identity.refresh_tokens')",
                        sql,
                        StringComparison.OrdinalIgnoreCase
                    );
                }
            }
            else
            {
                Assert.DoesNotContain(
                    "P02 principal cutover - fresh sign-in required",
                    sql,
                    StringComparison.Ordinal
                );
            }
            Assert.DoesNotContain("DROP ", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TRUNCATE ", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ALTER SCHEMA", sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertColumn(DbContext context, Type type, string property, string expected)
    {
        var entity = context.Model.FindEntityType(type)!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        Assert.Equal(expected, entity.FindProperty(property)!.GetColumnName(table));
    }

    private static IdentityDbContext CreateIdentityContext(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerIdentityDbContext(
                new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlServer().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.Oracle => new OracleIdentityDbContext(
                new DbContextOptionsBuilder<OracleIdentityDbContext>().UseOracle().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.PostgreSql => new PostgreSqlIdentityDbContext(
                new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>().UseNpgsql().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };

    private static ContactsDbContext CreateContactsContext(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerContactsDbContext(
                new DbContextOptionsBuilder<SqlServerContactsDbContext>().UseSqlServer().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.Oracle => new OracleContactsDbContext(
                new DbContextOptionsBuilder<OracleContactsDbContext>().UseOracle().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.PostgreSql => new PostgreSqlContactsDbContext(
                new DbContextOptionsBuilder<PostgreSqlContactsDbContext>().UseNpgsql().Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };
}
