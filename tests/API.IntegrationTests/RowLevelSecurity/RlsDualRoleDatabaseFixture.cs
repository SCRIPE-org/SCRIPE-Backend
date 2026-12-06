using System.Net;
using Communication.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using CRM.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using PartyKernel.Infrastructure.Persistence;
using TestCommon.Authorization;
using Venue.Infrastructure.Persistence;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Shared dual-role PostgreSQL fixture for zero-mock Row-Level Security adversarial verification.
/// Migrates key multi-schema module contexts and applies live RLS policies via
/// <c>scripe_migrator</c>, asserts that <c>scripe_app</c> has <c>rolsuper = false</c> and
/// <c>rolbypassrls = false</c>, and creates fully intercepted runtime DbContexts bound to
/// <c>scripe_app</c>.
/// </summary>
public sealed class RlsPostgreSqlFixture : IAsyncLifetime
{
    public const string MigratorConnectionVariable = "SCRIPE_RLS_MIGRATOR_POSTGRESQL_TEST";
    public const string AppConnectionVariable = "SCRIPE_RLS_APP_POSTGRESQL_TEST";

    private static readonly (string ModuleName, Type ContextType)[] ManagedContexts =
    [
        ("Core", typeof(PostgreSqlCoreDbContext)),
        ("Identity", typeof(PostgreSqlIdentityDbContext)),
        ("Integrations", typeof(PostgreSqlIntegrationsDbContext)),
        ("Entitlements", typeof(PostgreSqlEntitlementsDbContext)),
        ("Compliance", typeof(PostgreSqlComplianceDbContext)),
        ("CustomFields", typeof(PostgreSqlCustomFieldsDbContext)),
        ("CRM", typeof(PostgreSqlCRMDbContext)),
        ("Venue", typeof(PostgreSqlVenueDbContext)),
        ("PartyKernel", typeof(PostgreSqlPartyKernelDbContext)),
        ("Communication", typeof(PostgreSqlCommunicationDbContext)),
    ];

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

        // Fail-fast posture verification on the runtime role BEFORE migrating or running tests.
        await AssertAppRoleIsUnprivilegedAsync(appConn);

        // 1. Migrate all target multi-schema contexts using the privileged migrator role.
        foreach (var (moduleName, contextType) in ManagedContexts)
        {
            await using var context = CreateMigratorContext(contextType);
            await context.EnsureSchemaCreatedAsync();
            await context.Database.MigrateAsync();
        }

        // 2. Apply live PostgreSQL RLS bootstrap functions + policies via RlsPolicyProvisioner.
        var services = new ServiceCollection();
        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.PostgreSql.ToString(),
            ConnectionString = AppConnectionString,
            MigrationConnectionString = MigratorConnectionString,
            EnableRetryOnFailure = false,
            CommandTimeout = 60,
        };
        services.AddSingleton(dbOptions);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(dbOptions));
        services.AddSingleton<RlsPolicyRegistry>();

        var contextRegistry = new RlsDbContextRegistry(
            ManagedContexts.Select(m => new RlsDbContextRegistration(m.ModuleName, m.ContextType))
        );
        foreach (var (_, contextType) in ManagedContexts)
        {
            services.AddScoped(contextType, _ => CreateMigratorContext(contextType));
        }
        services.AddSingleton(contextRegistry);

        await using var provider = services.BuildServiceProvider();
        var provisioner = new RlsPolicyProvisioner(
            provider.GetRequiredService<RlsPolicyRegistry>(),
            contextRegistry,
            Microsoft.Extensions.Options.Options.Create(dbOptions),
            NullLogger<RlsPolicyProvisioner>.Instance
        );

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

        // 3. Grant least-privilege DML & helper function execution to scripe_app across all schemas.
        await EnsureAppRoleSchemaGrantsAsync(MigratorConnectionString, AppRoleName);

        IsConfigured = true;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// Creates a privileged <c>scripe_migrator</c> DbContext without RLS interceptors for test fixture
    /// seeding, post-attack state assertions, and cleanup.
    /// </summary>
    public TContext CreateMigratorContext<TContext>(ICurrentUser? currentUser = null)
        where TContext : BaseDbContext =>
        (TContext)CreateMigratorContext(typeof(TContext), currentUser);

    /// <summary>
    /// Creates a runtime <c>scripe_app</c> DbContext wired with all four real SCRIPE RLS interceptors
    /// (<see cref="TenantWriteGuardInterceptor"/>, <see cref="RlsDbTransactionInterceptor"/>,
    /// <see cref="RlsDbCommandInterceptor"/>, <see cref="RlsDbConnectionInterceptor"/>).
    /// </summary>
    public TContext CreateAppContext<TContext>(
        ICurrentUser currentUser,
        RlsEnforcementMode mode = RlsEnforcementMode.Enforce,
        string? customConnectionString = null,
        bool includeWriteGuard = true
    )
        where TContext : BaseDbContext
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        EnsureConfigured();

        var connStr = customConnectionString ?? AppConnectionString;
        var rlsOptions = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = mode != RlsEnforcementMode.Off,
                EnforcementMode = mode,
                VerifyRuntimeRoleOnStartup = false,
            }
        );
        var accessor = new RlsSessionContextAccessor(currentUser);
        var tracker = new RlsSessionStateTracker();

        var interceptors = new List<IInterceptor>(4);
        if (includeWriteGuard)
        {
            interceptors.Add(
                new TenantWriteGuardInterceptor(
                    accessor,
                    rlsOptions,
                    NullLogger<TenantWriteGuardInterceptor>.Instance
                )
            );
        }

        interceptors.Add(new RlsDbTransactionInterceptor(accessor, tracker, rlsOptions));
        interceptors.Add(
            new RlsDbCommandInterceptor(
                accessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbCommandInterceptor>.Instance
            )
        );
        interceptors.Add(
            new RlsDbConnectionInterceptor(
                accessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbConnectionInterceptor>.Instance
            )
        );

        return (TContext)
            CreatePostgreSqlContextInstance(
                typeof(TContext),
                connStr,
                currentUser,
                interceptors.ToArray()
            );
    }

    /// <summary>
    /// Opens a raw <see cref="NpgsqlConnection"/> as <c>scripe_app</c> (without EF interceptors)
    /// for raw SQL adversarial proofs, GUC hygiene assertions, and <c>EXPLAIN (ANALYZE)</c>.
    /// </summary>
    public async Task<NpgsqlConnection> OpenAppConnectionAsync(string? customConnectionString = null)
    {
        EnsureConfigured();
        var conn = new NpgsqlConnection(customConnectionString ?? AppConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>
    /// Opens a raw <see cref="NpgsqlConnection"/> as <c>scripe_migrator</c> for privileged inspection
    /// and fixture verification.
    /// </summary>
    public async Task<NpgsqlConnection> OpenMigratorConnectionAsync()
    {
        EnsureConfigured();
        var conn = new NpgsqlConnection(MigratorConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>
    /// Builds a constrained-pool <c>scripe_app</c> connection string for connection pool poisoning tests.
    /// </summary>
    public string BuildPooledAppConnectionString(int maxPoolSize = 4, int minPoolSize = 1)
    {
        EnsureConfigured();
        var builder = new NpgsqlConnectionStringBuilder(AppConnectionString)
        {
            Pooling = true,
            MaxPoolSize = maxPoolSize,
            MinPoolSize = minPoolSize,
            Timeout = 30,
            CommandTimeout = 30,
        };
        return builder.ConnectionString;
    }

    /// <summary>
    /// Applies PostgreSQL transaction-local RLS GUCs on an active transaction via <see cref="RlsProviderSqlAdapter"/>.
    /// </summary>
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

    private BaseDbContext CreateMigratorContext(Type contextType, ICurrentUser? currentUser = null)
    {
        var user =
            currentUser
            ?? FakeCurrentUser
                .SystemProtectedAdmin()
                .WithUsername("rls-fixture-migrator");
        return CreatePostgreSqlContextInstance(contextType, MigratorConnectionString, user, []);
    }

    private static BaseDbContext CreatePostgreSqlContextInstance(
        Type contextType,
        string connectionString,
        ICurrentUser currentUser,
        IInterceptor[] interceptors
    )
    {
        var builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType);
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
        builder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsAssembly(contextType.Assembly.GetName().Name)
        );

        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.PostgreSql.ToString(),
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
            CommandTimeout = 60,
        };

        return (BaseDbContext)
            Activator.CreateInstance(contextType, builder.Options, dbOptions, currentUser)!;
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
                    + $"(observed rolsuper={isSuper}, rolbypassrls={bypassRls}). Never run RLS proofs as a superuser or BYPASSRLS role."
            );
        }

        AppRoleName = roleName;
    }

    private static async Task EnsureAppRoleSchemaGrantsAsync(
        string migratorConnStr,
        string appRoleName
    )
    {
        var safeRole = SqlIdentifier.Require(appRoleName);
        await using var conn = new NpgsqlConnection(migratorConnStr);
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            DO $$
            DECLARE
                s text;
            BEGIN
                FOR s IN
                    SELECT schema_name
                    FROM information_schema.schemata
                    WHERE schema_name NOT IN ('pg_catalog', 'information_schema', 'pg_toast')
                      AND schema_name NOT LIKE 'pg_temp_%'
                      AND schema_name NOT LIKE 'pg_toast_temp_%'
                LOOP
                    EXECUTE format('GRANT USAGE ON SCHEMA %I TO %I', s, '{safeRole}');
                    EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO %I', s, '{safeRole}');
                    EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO %I', s, '{safeRole}');
                END LOOP;
            END $$;
            GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA "core" TO "{safeRole}";
            REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM PUBLIC;
            REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM "{safeRole}";
            """;
        await cmd.ExecuteNonQueryAsync();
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

    internal static void ValidateLoopbackScratchPostgreSqlConnection(
        string connectionString,
        string variableName
    )
    {
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var host = parsed.Host ?? string.Empty;
        var database = parsed.Database ?? string.Empty;

        var isLoopback =
            host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip));

        var isApprovedScratch =
            database.Contains("rls", StringComparison.OrdinalIgnoreCase)
            && (
                database.Contains("verify", StringComparison.OrdinalIgnoreCase)
                || database.Contains("test", StringComparison.OrdinalIgnoreCase)
            )
            && !database.Equals("SCRIPE_SHARED", StringComparison.OrdinalIgnoreCase)
            && !database.Equals("postgres", StringComparison.OrdinalIgnoreCase);

        if (!isLoopback || !isApprovedScratch)
        {
            throw new InvalidOperationException(
                $"{variableName} must target a loopback PostgreSQL host and a dedicated scratch database containing 'rls' and 'verify'/'test' (e.g. scripe_rls_verify_pg)."
            );
        }
    }
}

/// <summary>
/// Shared dual-role SQL Server fixture for zero-mock Row-Level Security acceptance verification.
/// Migrates core module contexts and applies SQL Server <c>SCHEMABINDING</c> filter/block policies
/// via <c>scripe_migrator</c>, asserts that <c>scripe_app</c> is neither <c>sysadmin</c> nor
/// <c>db_owner</c> and lacks <c>ALTER ANY SECURITY POLICY</c>, and builds intercepted runtime
/// DbContexts bound to <c>scripe_app</c>.
/// </summary>
public sealed class RlsSqlServerFixture : IAsyncLifetime
{
    public const string MigratorConnectionVariable = "SCRIPE_RLS_MIGRATOR_SQLSERVER_TEST";
    public const string AppConnectionVariable = "SCRIPE_RLS_APP_SQLSERVER_TEST";

    private static readonly (string ModuleName, Type ContextType)[] ManagedContexts =
    [
        ("Core", typeof(SqlServerCoreDbContext)),
        ("CRM", typeof(SqlServerCRMDbContext)),
        ("Entitlements", typeof(SqlServerEntitlementsDbContext)),
        ("CustomFields", typeof(SqlServerCustomFieldsDbContext)),
    ];

    public string MigratorConnectionString { get; private set; } = string.Empty;
    public string AppConnectionString { get; private set; } = string.Empty;
    public string AppUserName { get; private set; } = string.Empty;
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

        ValidateLocalScratchSqlServerConnection(migratorConn, MigratorConnectionVariable);
        ValidateLocalScratchSqlServerConnection(appConn, AppConnectionVariable);

        MigratorConnectionString = migratorConn;
        AppConnectionString = appConn;

        // Fail-fast posture verification on the runtime SQL Server user.
        await AssertSqlServerAppUserIsLeastPrivilegeAsync(appConn);

        // 1. Migrate key SQL Server contexts using the privileged migrator connection.
        foreach (var (_, contextType) in ManagedContexts)
        {
            await using var context = CreateMigratorContext(contextType);
            await context.EnsureSchemaCreatedAsync();
            await context.Database.MigrateAsync();
        }

        // 2. Apply SQL Server SCHEMABINDING filter + block policies via RlsPolicyProvisioner.
        var services = new ServiceCollection();
        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.SqlServer.ToString(),
            ConnectionString = AppConnectionString,
            MigrationConnectionString = MigratorConnectionString,
            EnableRetryOnFailure = false,
            CommandTimeout = 60,
        };
        services.AddSingleton(dbOptions);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(dbOptions));
        services.AddSingleton<RlsPolicyRegistry>();

        var contextRegistry = new RlsDbContextRegistry(
            ManagedContexts.Select(m => new RlsDbContextRegistration(m.ModuleName, m.ContextType))
        );
        foreach (var (_, contextType) in ManagedContexts)
        {
            services.AddScoped(contextType, _ => CreateMigratorContext(contextType));
        }
        services.AddSingleton(contextRegistry);

        await using var provider = services.BuildServiceProvider();
        var provisioner = new RlsPolicyProvisioner(
            provider.GetRequiredService<RlsPolicyRegistry>(),
            contextRegistry,
            Microsoft.Extensions.Options.Options.Create(dbOptions),
            NullLogger<RlsPolicyProvisioner>.Instance
        );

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
                $"RLS provisioning failed on SQL Server scratch database: {string.Join(" | ", applyResult.Errors)}"
            );
        }

        LastApplyResult = applyResult;
        IsConfigured = true;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public TContext CreateMigratorContext<TContext>(ICurrentUser? currentUser = null)
        where TContext : BaseDbContext =>
        (TContext)CreateMigratorContext(typeof(TContext), currentUser, enableBypassInterceptors: true);

    public TContext CreateAppContext<TContext>(
        ICurrentUser currentUser,
        RlsEnforcementMode mode = RlsEnforcementMode.Enforce,
        string? customConnectionString = null,
        bool includeWriteGuard = true
    )
        where TContext : BaseDbContext
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        EnsureConfigured();

        var connStr = customConnectionString ?? AppConnectionString;
        var rlsOptions = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = mode != RlsEnforcementMode.Off,
                EnforcementMode = mode,
                VerifyRuntimeRoleOnStartup = false,
            }
        );
        var accessor = new RlsSessionContextAccessor(currentUser);
        var tracker = new RlsSessionStateTracker();

        var interceptors = new List<IInterceptor>(4);
        if (includeWriteGuard)
        {
            interceptors.Add(
                new TenantWriteGuardInterceptor(
                    accessor,
                    rlsOptions,
                    NullLogger<TenantWriteGuardInterceptor>.Instance
                )
            );
        }

        interceptors.Add(new RlsDbTransactionInterceptor(accessor, tracker, rlsOptions));
        interceptors.Add(
            new RlsDbCommandInterceptor(
                accessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbCommandInterceptor>.Instance
            )
        );
        interceptors.Add(
            new RlsDbConnectionInterceptor(
                accessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbConnectionInterceptor>.Instance
            )
        );

        return (TContext)
            CreateSqlServerContextInstance(
                typeof(TContext),
                connStr,
                currentUser,
                interceptors.ToArray()
            );
    }

    public async Task<SqlConnection> OpenAppConnectionAsync(string? customConnectionString = null)
    {
        EnsureConfigured();
        var conn = new SqlConnection(customConnectionString ?? AppConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public async Task<SqlConnection> OpenMigratorConnectionAsync(bool withBypass = true)
    {
        EnsureConfigured();
        var conn = new SqlConnection(MigratorConnectionString);
        await conn.OpenAsync();
        if (withBypass)
        {
            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                transaction: null,
                DatabaseProvider.SqlServer,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: null,
                    HomeTenantId: null,
                    AllowedTenantIds: [],
                    IsPlatformScope: true,
                    ElevationReason: RlsElevationReason.SystemSeeder
                )
            );
        }

        return conn;
    }

    private BaseDbContext CreateMigratorContext(
        Type contextType,
        ICurrentUser? currentUser = null,
        bool enableBypassInterceptors = false
    )
    {
        var user =
            currentUser
            ?? FakeCurrentUser
                .SystemProtectedAdmin()
                .WithUsername("rls-sqlserver-migrator");

        if (!enableBypassInterceptors)
        {
            return CreateSqlServerContextInstance(contextType, MigratorConnectionString, user, []);
        }

        var rlsOptions = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
                VerifyRuntimeRoleOnStartup = false,
            }
        );
        var bypassAccessor = new FixedBypassRlsContextAccessor();
        var tracker = new RlsSessionStateTracker();
        IInterceptor[] interceptors =
        [
            new RlsDbTransactionInterceptor(bypassAccessor, tracker, rlsOptions),
            new RlsDbCommandInterceptor(
                bypassAccessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbCommandInterceptor>.Instance
            ),
            new RlsDbConnectionInterceptor(
                bypassAccessor,
                tracker,
                rlsOptions,
                NullLogger<RlsDbConnectionInterceptor>.Instance
            ),
        ];

        return CreateSqlServerContextInstance(
            contextType,
            MigratorConnectionString,
            user,
            interceptors
        );
    }

    private sealed class FixedBypassRlsContextAccessor : IRlsContextAccessor
    {
        private static readonly RlsSessionContextSnapshot BypassSnapshot = new(
            EffectiveTenantId: null,
            HomeTenantId: null,
            AllowedTenantIds: [],
            IsPlatformScope: true,
            ElevationReason: RlsElevationReason.SystemSeeder
        );

        public RlsSessionContextSnapshot Capture() => BypassSnapshot;
    }

    private static BaseDbContext CreateSqlServerContextInstance(
        Type contextType,
        string connectionString,
        ICurrentUser currentUser,
        IInterceptor[] interceptors
    )
    {
        var builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType);
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
        builder.UseSqlServer(
            connectionString,
            sql => sql.MigrationsAssembly(contextType.Assembly.GetName().Name)
        );

        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = DatabaseProvider.SqlServer.ToString(),
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
            CommandTimeout = 60,
        };

        return (BaseDbContext)
            Activator.CreateInstance(contextType, builder.Options, dbOptions, currentUser)!;
    }

    private async Task AssertSqlServerAppUserIsLeastPrivilegeAsync(string appConnStr)
    {
        await using var conn = new SqlConnection(appConnStr);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                USER_NAME(),
                CAST(ISNULL(IS_SRVROLEMEMBER('sysadmin'), 0) AS int),
                CAST(ISNULL(IS_ROLEMEMBER('db_owner'), 0) AS int),
                CAST(ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY'), 0) AS int);
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException(
                "Could not inspect SQL Server runtime user privilege posture."
            );
        }

        var userName = reader.GetString(0);
        var isSysAdmin = reader.GetInt32(1) == 1;
        var isDbOwner = reader.GetInt32(2) == 1;
        var canAlterPolicy = reader.GetInt32(3) == 1;

        if (isSysAdmin || isDbOwner || canAlterPolicy)
        {
            throw new InvalidOperationException(
                $"FAIL-FAST SQL SERVER RLS VIOLATION: Runtime user '{userName}' is over-privileged "
                    + $"(sysadmin={isSysAdmin}, db_owner={isDbOwner}, alterAnySecurityPolicy={canAlterPolicy})."
            );
        }

        AppUserName = userName;
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                $"SQL Server RLS fixture is not configured. Set {MigratorConnectionVariable} and {AppConnectionVariable}."
            );
        }
    }

    internal static void ValidateLocalScratchSqlServerConnection(
        string connectionString,
        string variableName
    )
    {
        var parsed = new SqlConnectionStringBuilder(connectionString);
        var dataSource = parsed.DataSource ?? string.Empty;
        var database = parsed.InitialCatalog ?? string.Empty;

        var isLocal =
            dataSource.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith(".", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("(local)", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase);

        var isApprovedScratch =
            database.Contains("rls", StringComparison.OrdinalIgnoreCase)
            && (
                database.Contains("verify", StringComparison.OrdinalIgnoreCase)
                || database.Contains("test", StringComparison.OrdinalIgnoreCase)
            )
            && !database.Equals("SCRIPE_SHARED", StringComparison.OrdinalIgnoreCase)
            && !database.Equals("master", StringComparison.OrdinalIgnoreCase);

        if (!isLocal || !isApprovedScratch)
        {
            throw new InvalidOperationException(
                $"{variableName} must target a local SQL Server instance and a dedicated scratch database containing 'rls' and 'verify'/'test' (e.g. scripe_rls_verify_sql)."
            );
        }
    }
}
