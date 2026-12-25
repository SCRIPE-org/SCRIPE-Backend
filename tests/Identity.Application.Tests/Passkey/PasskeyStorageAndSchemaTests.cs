using System.ComponentModel.DataAnnotations;
using System.Reflection;
using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;
using OracleSliceMigration = Identity.Infrastructure.Migrations.Oracle.AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage;
using PostgreSqlSliceMigration = Identity.Infrastructure.Migrations.PostgreSql.AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage;
using SqlServerSliceMigration = Identity.Infrastructure.Migrations.SqlServer.AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage;

namespace Identity.Application.Tests.Passkey;

/// <summary>
/// Schema, model-configuration, and multi-database migration verification tests for
/// <c>PK-01</c> (filtered passkey credential uniqueness), <c>PK-05</c> (<c>DeviceName</c> sizing),
/// <c>GAP-05</c> (<c>RpId</c>/<c>RegistrationOrigin</c>), and <c>MFA-02</c> (<c>TwoFactorSecret</c> sizing).
/// </summary>
public sealed class PasskeyStorageAndSchemaTests
{
    [Fact]
    public void DomainEntities_ShouldDeclareExpectedMaxLengths_ForPasskeyAndTotpColumns()
    {
        GetMaxLength(typeof(UserPasskey), nameof(UserPasskey.DeviceName)).Should().Be(200);
        GetMaxLength(typeof(UserPasskey), nameof(UserPasskey.RpId)).Should().Be(253);
        GetMaxLength(typeof(UserPasskey), nameof(UserPasskey.RegistrationOrigin))
            .Should()
            .Be(255);
        GetMaxLength(typeof(WebAuthnChallenge), nameof(WebAuthnChallenge.RpId)).Should().Be(253);
        GetMaxLength(typeof(global::Identity.Domain.Entities.User), nameof(global::Identity.Domain.Entities.User.TwoFactorSecret)).Should().Be(512);
        GetMaxLength(typeof(CustomerAccount), nameof(CustomerAccount.TwoFactorSecret))
            .Should()
            .Be(512);
    }

    [Theory]
    [InlineData("SqlServer")]
    [InlineData("PostgreSql")]
    [InlineData("Oracle")]
    public void ProviderDbContextModels_ShouldConfigureExpectedColumnSizesAndCredentialIndexes(
        string provider
    )
    {
        using IdentityDbContext db = CreateProviderDbContext(provider);
        var model = db.Model;

        var passkeyEntity = model.FindEntityType(typeof(UserPasskey))!;
        passkeyEntity
            .FindProperty(nameof(UserPasskey.DeviceName))!
            .GetMaxLength()
            .Should()
            .Be(200);
        passkeyEntity.FindProperty(nameof(UserPasskey.RpId))!.GetMaxLength().Should().Be(253);
        passkeyEntity
            .FindProperty(nameof(UserPasskey.RegistrationOrigin))!
            .GetMaxLength()
            .Should()
            .Be(255);

        var credentialIndex = passkeyEntity
            .GetIndexes()
            .Single(ix =>
                ix.Properties.Count == 1
                && ix.Properties[0].Name == nameof(UserPasskey.CredentialId)
            );

        if (provider == "SqlServer")
        {
            credentialIndex.IsUnique.Should().BeTrue();
            credentialIndex.GetFilter().Should().Be("\"IsDeleted\" = 0");
        }
        else if (provider == "PostgreSql")
        {
            credentialIndex.IsUnique.Should().BeTrue();
            credentialIndex.GetFilter().Should().Be("\"is_deleted\" = false");
        }
        else
        {
            credentialIndex.IsUnique.Should().BeFalse();
            credentialIndex.GetFilter().Should().BeNull();
        }

        var challengeEntity = model.FindEntityType(typeof(WebAuthnChallenge))!;
        challengeEntity
            .FindProperty(nameof(WebAuthnChallenge.RpId))!
            .GetMaxLength()
            .Should()
            .Be(253);

        model
            .FindEntityType(typeof(global::Identity.Domain.Entities.User))!
            .FindProperty(nameof(global::Identity.Domain.Entities.User.TwoFactorSecret))!
            .GetMaxLength()
            .Should()
            .Be(512);
        model
            .FindEntityType(typeof(CustomerAccount))!
            .FindProperty(nameof(CustomerAccount.TwoFactorSecret))!
            .GetMaxLength()
            .Should()
            .Be(512);
    }

    [Theory]
    [InlineData(
        "SqlServer",
        "Microsoft.EntityFrameworkCore.SqlServer",
        "EXEC(N'UPDATE [identity].[AdminPasskeys] SET [RpId] = N''admin.scripe.org''"
    )]
    [InlineData(
        "PostgreSql",
        "Npgsql.EntityFrameworkCore.PostgreSQL",
        "UPDATE \"identity\".\"admin_passkeys\""
    )]
    [InlineData(
        "Oracle",
        "Oracle.EntityFrameworkCore",
        "CREATE UNIQUE INDEX \"IDENTITY\".\"IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID\""
    )]
    public void MultiDbMigrations_ShouldEmitBackfillSqlAndProviderSpecificUniqueConstraint(
        string provider,
        string activeProvider,
        string expectedUpSqlFragment
    )
    {
        Migration migration = provider switch
        {
            "SqlServer" => new SqlServerSliceMigration(),
            "PostgreSql" => new PostgreSqlSliceMigration(),
            _ => new OracleSliceMigration(),
        };

        var upBuilder = new MigrationBuilder(activeProvider);
        InvokeMigrationMethod(migration, "Up", upBuilder);

        var sqlStatements = upBuilder
            .Operations.OfType<SqlOperation>()
            .Select(op => op.Sql)
            .ToList();
        sqlStatements
            .Should()
            .Contain(sql => sql.Contains(expectedUpSqlFragment, StringComparison.Ordinal));
        sqlStatements
            .Should()
            .Contain(sql => sql.Contains("admin.scripe.org", StringComparison.Ordinal));

        var touchedTables = upBuilder
            .Operations.OfType<AddColumnOperation>()
            .Select(op => op.Table)
            .Concat(upBuilder.Operations.OfType<AlterColumnOperation>().Select(op => op.Table))
            .Select(t => t.ToLowerInvariant())
            .Distinct()
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        var expectedTables = new[] { "admin_passkeys", "web_authn_challenges", "admins", "users" }
            .Select(t =>
                provider == "SqlServer" ? t.Replace("_", string.Empty, StringComparison.Ordinal) : t
            )
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();
        touchedTables.Should().BeEquivalentTo(expectedTables);

        if (provider == "Oracle")
        {
            var downBuilder = new MigrationBuilder(activeProvider);
            InvokeMigrationMethod(migration, "Down", downBuilder);
            downBuilder
                .Operations.OfType<SqlOperation>()
                .Select(op => op.Sql)
                .Should()
                .Contain(sql =>
                    sql.Contains(
                        "DROP INDEX \"IDENTITY\".\"IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID\"",
                        StringComparison.Ordinal
                    )
                );
        }
    }

    private static int? GetMaxLength(Type type, string propertyName) =>
        type.GetProperty(propertyName)!.GetCustomAttribute<MaxLengthAttribute>()?.Length;

    private static IdentityDbContext CreateProviderDbContext(string provider)
    {
        var dbOptions = new DatabaseOptions { Provider = provider };
        return provider switch
        {
            "SqlServer" => new SqlServerIdentityDbContext(
                new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
                    .UseSqlServer("Server=localhost;Database=scripe_test")
                    .Options,
                dbOptions
            ),
            "PostgreSql" => new PostgreSqlIdentityDbContext(
                new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                    .UseNpgsql("Host=localhost;Database=scripe_test")
                    .Options,
                dbOptions
            ),
            _ => new OracleIdentityDbContext(
                new DbContextOptionsBuilder<OracleIdentityDbContext>()
                    .UseOracle("Data Source=localhost:1521/XEPDB1")
                    .Options,
                dbOptions
            ),
        };
    }

    private static void InvokeMigrationMethod(
        Migration migration,
        string methodName,
        MigrationBuilder builder
    )
    {
        var method = migration
            .GetType()
            .GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                [typeof(MigrationBuilder)],
                null
            )!;
        method.Invoke(migration, [builder]);
    }
}
