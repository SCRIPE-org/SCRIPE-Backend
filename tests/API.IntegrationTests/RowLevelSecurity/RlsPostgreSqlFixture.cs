using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Shared dual-role PostgreSQL fixture for zero-mock Row-Level Security verification across all
/// 22 SCRIPE module DbContexts, migrating with <c>scripe_migrator</c> and exercising attacks via
/// least-privilege <c>scripe_app</c> (<c>NOSUPERUSER NOBYPASSRLS</c>).
/// </summary>
public sealed class RlsPostgreSqlFixture : IAsyncLifetime
{
    public const string MigratorConnectionVariable = "SCRIPE_RLS_MIGRATOR_POSTGRESQL_TEST";
    public const string AppConnectionVariable = "SCRIPE_RLS_APP_POSTGRESQL_TEST";

    public IReadOnlyList<(string ModuleName, Type ContextType)> AllManagedContexts =>
        RlsFixtureModuleCatalog.AllPostgreSqlContexts;

    public string MigratorConnectionString { get; private set; } = string.Empty;
    public string AppConnectionString { get; private set; } = string.Empty;
    public string AppRoleName { get; private set; } = string.Empty;
    public bool IsConfigured { get; private set; }
    public RlsApplyResult? LastApplyResult { get; private set; }

    public async Task InitializeAsync()
    {
        var migratorConn = Environment.GetEnvironmentVariable(MigratorConnectionVariable);
        var appConn = Environment.GetEnvironmentVariable(AppConnectionVariable);

        if (string.IsNullOrWhiteSpace(migratorConn) || string.IsNullOrWhiteSpace(appConn))
        {
            IsConfigured = false;
            return;
        }

        ValidateLoopbackScratchPostgreSqlConnection(migratorConn, MigratorConnectionVariable);
        ValidateLoopbackScratchPostgreSqlConnection(appConn, AppConnectionVariable);

        MigratorConnectionString = migratorConn;
        AppConnectionString = appConn;

        await AssertAppRoleIsUnprivilegedAsync(appConn);

        foreach (var (_, contextType) in AllManagedContexts)
        {
            await using var context = CreateMigratorContext(contextType);
            await context.EnsureSchemaCreatedAsync();
            await context.Database.MigrateAsync();
        }

        await using var provider = BuildVerificationServiceProvider(useMigratorConnection: true);
        var provisioner = provider.GetRequiredService<RlsPolicyProvisioner>();
        var applyResult = await provisioner.ApplyAsync(
            provider,
            moduleName: null,
            mode: RlsEnforcementMode.Enforce,
            environmentName: "Testing",
            dryRun: false
        );

        if (!applyResult.Ok)
        {
            throw new InvalidOperationException(
                $"RLS provisioning failed on PostgreSQL scratch database: {string.Join(" | ", applyResult.Errors)}"
            );
        }

        LastApplyResult = applyResult;
        await RlsFixtureSupport.GrantAllPostgreSqlSchemasAsync(
            MigratorConnectionString,
            AppRoleName
        );
        IsConfigured = true;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public TContext CreateMigratorContext<TContext>(ICurrentUser? currentUser = null)
        where TContext : BaseDbContext =>
        (TContext)CreateMigratorContext(typeof(TContext), currentUser);

    public TContext CreateAppContext<TContext>(
        ICurrentUser currentUser,
        RlsEnforcementMode mode = RlsEnforcementMode.Enforce,
        string? customConnectionString = null,
        bool includeWriteGuard = true,
        bool enableRetryOnFailure = false
    )
        where TContext : BaseDbContext
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        EnsureConfigured();

        var connStr = customConnectionString ?? AppConnectionString;
        var interceptors = RlsFixtureSupport.BuildRlsInterceptors(
            currentUser,
            mode,
            includeWriteGuard
        );

        return (TContext)
            RlsFixtureModuleCatalog.CreatePostgreSqlContext(
                typeof(TContext),
                connStr,
                currentUser,
                interceptors,
                enableRetryOnFailure
            );
    }

    public ServiceProvider BuildVerificationServiceProvider(
        bool useMigratorConnection,
        Action<RowLevelSecurityOptions>? configureRls = null
    )
    {
        var user = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithUsername(useMigratorConnection ? "rls-fixture-migrator" : "rls-fixture-verifier");

        return RlsFixtureSupport.BuildVerificationServiceProvider(
            AllManagedContexts,
            DatabaseProvider.PostgreSql,
            useMigratorConnection ? MigratorConnectionString : AppConnectionString,
            MigratorConnectionString,
            ctxType =>
                useMigratorConnection
                    ? CreateMigratorContext(ctxType, user)
                    : RlsFixtureModuleCatalog.CreatePostgreSqlContext(
                        ctxType,
                        AppConnectionString,
                        user,
                        RlsFixtureSupport.BuildRlsInterceptors(
                            user,
                            RlsEnforcementMode.Enforce,
                            includeWriteGuard: true
                        )
                    ),
            configureRls
        );
    }

    public async Task<NpgsqlConnection> OpenAppConnectionAsync(
        string? customConnectionString = null
    )
    {
        EnsureConfigured();
        var conn = new NpgsqlConnection(customConnectionString ?? AppConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public async Task<NpgsqlConnection> OpenMigratorConnectionAsync()
    {
        EnsureConfigured();
        var conn = new NpgsqlConnection(MigratorConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public string BuildPooledAppConnectionString(int maxPoolSize = 4, int minPoolSize = 1)
    {
        EnsureConfigured();
        var builder = new NpgsqlConnectionStringBuilder(AppConnectionString)
        {
            Pooling = true,
            MaxPoolSize = maxPoolSize,
            MinPoolSize = minPoolSize,
            NoResetOnClose = false,
            ConnectionIdleLifetime = 30,
        };
        return builder.ConnectionString;
    }

    public static Task StampSessionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        RlsSessionContextSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) =>
        RlsProviderSqlAdapter.ApplyContextAsync(
            connection,
            transaction,
            DatabaseProvider.PostgreSql,
            snapshot,
            cancellationToken
        );

    internal static void ValidateLoopbackScratchPostgreSqlConnection(
        string connectionString,
        string variableName
    ) =>
        RlsFixtureSupport.ValidateLoopbackScratchPostgreSqlConnection(
            connectionString,
            variableName
        );

    private BaseDbContext CreateMigratorContext(Type contextType, ICurrentUser? currentUser = null)
    {
        var user = currentUser
            ?? FakeCurrentUser.SystemProtectedAdmin().WithUsername("rls-fixture-migrator");
        return RlsFixtureModuleCatalog.CreatePostgreSqlContext(
            contextType,
            MigratorConnectionString,
            user,
            []
        );
    }

    private async Task AssertAppRoleIsUnprivilegedAsync(string appConnStr)
    {
        await using var conn = new NpgsqlConnection(appConnStr);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT rolname, rolsuper, rolbypassrls FROM pg_catalog.pg_roles WHERE rolname = current_user;";

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException(
                "Could not resolve current PostgreSQL runtime role in pg_roles."
            );
        }

        var roleName = reader.GetString(0);
        var isSuper = reader.GetBoolean(1);
        var bypassRls = reader.GetBoolean(2);

        if (isSuper || bypassRls)
        {
            throw new InvalidOperationException(
                $"FAIL-FAST RLS VIOLATION: Runtime role '{roleName}' must have rolsuper=false and rolbypassrls=false "
                    + $"(observed rolsuper={isSuper}, rolbypassrls={bypassRls})."
            );
        }

        AppRoleName = roleName;
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                $"PostgreSQL RLS fixture is not configured. Set {MigratorConnectionVariable} and {AppConnectionVariable}."
            );
        }
    }
}
