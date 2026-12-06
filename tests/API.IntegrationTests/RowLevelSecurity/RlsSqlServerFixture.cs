using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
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
using Marketplace.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TestCommon.Authorization;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Shared dual-role SQL Server fixture for zero-mock Row-Level Security acceptance verification
/// across Core, Identity, Integrations, Entitlements, CustomFields, CRM, and Marketplace.
/// </summary>
public sealed class RlsSqlServerFixture : IAsyncLifetime
{
    public const string MigratorConnectionVariable = "SCRIPE_RLS_MIGRATOR_SQLSERVER_TEST";
    public const string AppConnectionVariable = "SCRIPE_RLS_APP_SQLSERVER_TEST";

    public IReadOnlyList<(string ModuleName, Type ContextType)> AllManagedContexts =>
        RlsFixtureModuleCatalog.CoreSqlServerContexts;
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

        await AssertSqlServerAppUserIsLeastPrivilegeAsync(appConn);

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
                $"RLS provisioning failed on SQL Server scratch database: {string.Join(" | ", applyResult.Errors)}"
            );
        }

        LastApplyResult = applyResult;
        IsConfigured = true;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public TContext CreateMigratorContext<TContext>(ICurrentUser? currentUser = null)
        where TContext : BaseDbContext =>
        (TContext)CreateMigratorContext(
            typeof(TContext),
            currentUser,
            enableBypassInterceptors: true
        );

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
        var interceptors = RlsFixtureSupport.BuildRlsInterceptors(
            currentUser,
            mode,
            includeWriteGuard
        );

        return (TContext)CreateSqlServerContextInstance(
            typeof(TContext),
            connStr,
            currentUser,
            interceptors
        );
    }

    public ServiceProvider BuildVerificationServiceProvider(
        bool useMigratorConnection,
        Action<RowLevelSecurityOptions>? configureRls = null
    )
    {
        var user = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithUsername(
                useMigratorConnection ? "rls-sqlserver-migrator" : "rls-sqlserver-verifier"
            );

        return RlsFixtureSupport.BuildVerificationServiceProvider(
            AllManagedContexts,
            DatabaseProvider.SqlServer,
            useMigratorConnection ? MigratorConnectionString : AppConnectionString,
            MigratorConnectionString,
            ctxType =>
                useMigratorConnection
                    ? CreateMigratorContext(ctxType, user, enableBypassInterceptors: true)
                    : CreateSqlServerContextInstance(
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

    internal static void ValidateLocalScratchSqlServerConnection(
        string connectionString,
        string variableName
    ) => RlsFixtureSupport.ValidateLocalScratchSqlServerConnection(connectionString, variableName);

    private BaseDbContext CreateMigratorContext(
        Type contextType,
        ICurrentUser? currentUser = null,
        bool enableBypassInterceptors = false
    )
    {
        var user = currentUser
            ?? FakeCurrentUser.SystemProtectedAdmin().WithUsername("rls-sqlserver-migrator");
        var interceptors = enableBypassInterceptors
            ? RlsFixtureSupport.BuildSqlBypassInterceptors()
            : [];

        return CreateSqlServerContextInstance(
            contextType,
            MigratorConnectionString,
            user,
            interceptors
        );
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
        builder.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(contextType.Assembly.GetName().Name)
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
}
