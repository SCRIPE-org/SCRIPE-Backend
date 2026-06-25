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
        _respawner = await Respawner.CreateAsync(Factory.ConnectionString, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            TablesToIgnore = new Table[] { "__EFMigrationsHistory" }
        });
    }

    public async Task DisposeAsync()
    {
        if (_respawner != null)
        {
            await _respawner.ResetAsync(Factory.ConnectionString);
        }
    }
}

[CollectionDefinition("DatabaseCollection")]
public class DatabaseCollection : ICollectionFixture<TestWebApplicationFactory> { }
