namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>Verifies the migration boundary for the module-scoped API test host.</summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class RlsMigrationHistoryTests(RlsPostgreSqlFixture fixture)
{
    [RlsPostgreSqlFact]
    public async Task SchemaGrants_KeepModuleHistoryPrivate_AndAllowOrdinaryTables()
    {
        await using var connection = await fixture.OpenMigratorConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var setup = connection.CreateCommand();
        setup.CommandText = """
            CREATE SCHEMA module_history_probe;
            CREATE TABLE module_history_probe."__EFMigrationsHistory" (LIKE public."__EFMigrationsHistory");
            CREATE TABLE module_history_probe.accounts (id uuid PRIMARY KEY);
            GRANT SELECT ON module_history_probe."__EFMigrationsHistory" TO PUBLIC;
            """;
        await setup.ExecuteNonQueryAsync();

        await RlsFixtureSupport.GrantAllPostgreSqlSchemasAsync(connection, fixture.AppRoleName);

        await using var verify = connection.CreateCommand();
        verify.CommandText = """
            SELECT NOT has_table_privilege(@role, 'module_history_probe."__EFMigrationsHistory"', 'SELECT,INSERT,UPDATE,DELETE')
               AND NOT has_table_privilege(@role, 'public."__EFMigrationsHistory"', 'SELECT,INSERT,UPDATE,DELETE')
               AND has_table_privilege(@role, 'module_history_probe.accounts', 'SELECT')
               AND has_table_privilege(@role, 'module_history_probe.accounts', 'INSERT');
            """;
        verify.Parameters.AddWithValue("role", fixture.AppRoleName);
        var protectedHistory = await verify.ExecuteScalarAsync();
        await transaction.RollbackAsync();
        Assert.True(Assert.IsType<bool>(protectedHistory));
    }
}
