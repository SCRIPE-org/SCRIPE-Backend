using Npgsql;
using Respawn;
using Respawn.Graph;
using Xunit;

namespace API.IntegrationTests;

[Collection("DatabaseCollection")]
public abstract class BaseIntegrationTest : IAsyncLifetime
{
    protected readonly TestWebApplicationFactory Factory;
    protected readonly HttpClient Client;
    private Respawner? _respawner;

    protected BaseIntegrationTest(TestWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(Factory.MigrationConnectionString);
        await connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(
            connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                TablesToIgnore = new Table[] { "__EFMigrationsHistory" },
            }
        );
    }

    public async Task DisposeAsync()
    {
        if (_respawner != null)
        {
            await using var connection = new NpgsqlConnection(Factory.MigrationConnectionString);
            await connection.OpenAsync();
            await _respawner.ResetAsync(connection);
        }
    }
}

[CollectionDefinition("DatabaseCollection")]
public class DatabaseCollection : ICollectionFixture<TestWebApplicationFactory> { }
