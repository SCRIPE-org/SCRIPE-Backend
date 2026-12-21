using System.Net;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace API.IntegrationTests.RowLevelSecurity;

internal static class RlsFixtureSupport
{
    internal static IInterceptor[] BuildRlsInterceptors(
        ICurrentUser currentUser,
        RlsEnforcementMode mode,
        bool includeWriteGuard
    )
    {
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

        return interceptors.ToArray();
    }

    internal static IInterceptor[] BuildSqlBypassInterceptors()
    {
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

        return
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
    }

    internal static ServiceProvider BuildVerificationServiceProvider(
        IReadOnlyList<(string ModuleName, Type ContextType)> managedContexts,
        DatabaseProvider provider,
        string runtimeConnectionString,
        string migrationConnectionString,
        Func<Type, BaseDbContext> contextFactory,
        Action<RowLevelSecurityOptions>? configureRls = null
    )
    {
        var services = new ServiceCollection();
        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = provider.ToString(),
            ConnectionString = runtimeConnectionString,
            MigrationConnectionString = migrationConnectionString,
            EnableRetryOnFailure = false,
            CommandTimeout = 60,
        };
        var rlsOptions = new RowLevelSecurityOptions
        {
            Enabled = true,
            EnforcementMode = RlsEnforcementMode.Enforce,
            VerifyRuntimeRoleOnStartup = true,
            AllowUnrestrictedRuntimeRoleInDevelopment = false,
        };
        configureRls?.Invoke(rlsOptions);

        services.AddLogging();
        services.AddSingleton(dbOptions);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(dbOptions));
        services.AddSingleton(rlsOptions);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(rlsOptions));
        services.AddSingleton<RlsPolicyRegistry>();

        var contextRegistry = new RlsDbContextRegistry(
            managedContexts.Select(m => new RlsDbContextRegistration(m.ModuleName, m.ContextType))
        );
        foreach (var (_, contextType) in managedContexts)
        {
            services.AddScoped(contextType, _ => contextFactory(contextType));
        }

        services.AddSingleton(contextRegistry);
        services.AddSingleton<RlsPolicyProvisioner>();
        services.AddSingleton<RlsVerificationProbe>();
        return services.BuildServiceProvider();
    }

    internal static async Task GrantAllPostgreSqlSchemasAsync(
        string migratorConnStr,
        string appRoleName
    )
    {
        await using var conn = new NpgsqlConnection(migratorConnStr);
        await conn.OpenAsync();
        await GrantAllPostgreSqlSchemasAsync(conn, appRoleName);
    }

    internal static async Task GrantAllPostgreSqlSchemasAsync(
        NpgsqlConnection conn,
        string appRoleName
    )
    {
        var safeRole = SqlIdentifier.Require(appRoleName);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            CREATE SCHEMA IF NOT EXISTS "hangfire";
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
                    -- The API factory uses module search paths. The RLS fixture uses public.
                    IF to_regclass(format('%I.%I', s, '__EFMigrationsHistory')) IS NOT NULL THEN
                        EXECUTE format('REVOKE ALL ON TABLE %I.%I FROM PUBLIC, %I', s, '__EFMigrationsHistory', '{safeRole}');
                    END IF;
                END LOOP;
            END $$;
            ALTER DEFAULT PRIVILEGES IN SCHEMA "hangfire"
                GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO "{safeRole}";
            ALTER DEFAULT PRIVILEGES IN SCHEMA "hangfire"
                GRANT USAGE, SELECT ON SEQUENCES TO "{safeRole}";
            GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA "core" TO "{safeRole}";
            """;
        await cmd.ExecuteNonQueryAsync();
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
                $"{variableName} must target a loopback PostgreSQL host and a dedicated scratch database containing 'rls' and 'verify'/'test'."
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
                $"{variableName} must target a local SQL Server instance and a dedicated scratch database containing 'rls' and 'verify'/'test'."
            );
        }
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
}
