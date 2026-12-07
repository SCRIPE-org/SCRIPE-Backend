using System.Data;
using System.Data.Common;
using System.Globalization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Captures the outcome of a database runtime role RLS privilege verification probe.
/// </summary>
/// <param name="Skipped">True when verification was skipped (for example, non-relational provider or RLS disabled).</param>
/// <param name="Provider">Resolved database provider, if relational.</param>
/// <param name="DatabasePrincipal">Connected database login or role name, if probed.</param>
/// <param name="HasBypassPrivilege">True if the runtime principal holds privileges that bypass database RLS.</param>
/// <param name="Detail">Human-readable diagnostic detail describing the privilege check result.</param>
public sealed record RlsRoleVerificationResult(
    bool Skipped,
    DatabaseProvider? Provider,
    string? DatabasePrincipal,
    bool HasBypassPrivilege,
    string Detail
);

/// <summary>
/// Startup hosted service and callable verifier that inspects the connected relational database
/// runtime role to ensure it cannot silently bypass Row-Level Security policies.
/// Checks <c>rolsuper OR rolbypassrls</c> on PostgreSQL,
/// <c>IS_SRVROLEMEMBER('sysadmin') = 1 OR IS_MEMBER('db_owner') = 1 OR HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY') = 1</c>
/// on SQL Server, and <c>EXEMPT ACCESS POLICY</c> in <c>SESSION_PRIVS</c> on Oracle.
/// </summary>
public sealed class RlsRuntimeRoleVerifier : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<RowLevelSecurityOptions> _options;
    private readonly ILogger<RlsRuntimeRoleVerifier> _logger;
    private readonly IHostEnvironment? _environment;
    private readonly RlsDbContextRegistry? _contextRegistry;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsRuntimeRoleVerifier"/> class.
    /// </summary>
    /// <param name="scopeFactory">Scope factory used to resolve registered <see cref="DbContext"/> instances during startup.</param>
    /// <param name="options">Configured Row-Level Security options.</param>
    /// <param name="logger">Structured logger for verification diagnostics.</param>
    /// <param name="environment">Optional host environment used to guard development-only bypass overrides.</param>
    /// <param name="contextRegistry">Optional registry of all module <see cref="DbContext"/> types for Multi-DB startup verification.</param>
    public RlsRuntimeRoleVerifier(
        IServiceScopeFactory scopeFactory,
        IOptions<RowLevelSecurityOptions> options,
        ILogger<RlsRuntimeRoleVerifier> logger,
        IHostEnvironment? environment = null,
        RlsDbContextRegistry? contextRegistry = null
    )
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _environment = environment;
        _contextRegistry = contextRegistry;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var opts = _options.Value;
        if (
            !opts.Enabled
            || opts.EnforcementMode == RlsEnforcementMode.Off
            || !opts.VerifyRuntimeRoleOnStartup
        )
        {
            _logger.LogDebug(
                "Skipping RLS startup runtime role verification (Enabled={Enabled}, Mode={Mode}, VerifyOnStartup={Verify}).",
                opts.Enabled,
                opts.EnforcementMode,
                opts.VerifyRuntimeRoleOnStartup
            );
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var registry =
            _contextRegistry ?? scope.ServiceProvider.GetService<RlsDbContextRegistry>();
        var registrations =
            registry is not null && registry.GetAll().Count > 0
                ? registry.GetAll()
                : [new RlsDbContextRegistration("Core", typeof(CoreDbContext))];

        var verifiedConnections = new HashSet<string>(StringComparer.Ordinal);
        var probedAnyContext = false;

        foreach (var registration in registrations)
        {
            if (scope.ServiceProvider.GetService(registration.ContextType) is not DbContext dbContext)
            {
                continue;
            }

            probedAnyContext = true;

            if (!dbContext.Database.IsRelational())
            {
                continue;
            }

            var connection = dbContext.Database.GetDbConnection();
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, dbContext);
            var connStr = connection.ConnectionString;
            if (provider is null || string.IsNullOrWhiteSpace(connStr))
            {
                continue;
            }

            var dedupeKey = $"{provider.Value}|{connStr.Trim()}";
            if (!verifiedConnections.Add(dedupeKey))
            {
                _logger.LogDebug(
                    "Skipping duplicate RLS runtime role probe for module '{Module}' (identical {Provider} connection string already verified).",
                    registration.ModuleName,
                    provider.Value
                );
                continue;
            }

            _logger.LogDebug(
                "Verifying RLS runtime database role for module '{Module}' ({Provider}).",
                registration.ModuleName,
                provider.Value
            );

            await VerifyAsync(dbContext, cancellationToken);
        }

        if (!probedAnyContext)
        {
            _logger.LogDebug(
                "Skipping RLS startup runtime role verification because no registered DbContext was resolved in this host role."
            );
        }
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Probes the supplied <see cref="DbContext"/> connection to confirm that the database runtime role
    /// does not possess RLS-bypassing privileges.
    /// </summary>
    /// <param name="dbContext">The database context whose relational connection should be verified.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A structured <see cref="RlsRoleVerificationResult"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown in <see cref="RlsEnforcementMode.Enforce"/> mode when the connected database role
    /// can bypass Row-Level Security and development override is not explicitly enabled.
    /// </exception>
    public async Task<RlsRoleVerificationResult> VerifyAsync(
        DbContext dbContext,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var opts = _options.Value;
        if (!opts.Enabled || opts.EnforcementMode == RlsEnforcementMode.Off)
        {
            return new RlsRoleVerificationResult(
                Skipped: true,
                Provider: null,
                DatabasePrincipal: null,
                HasBypassPrivilege: false,
                Detail: "Row-Level Security enforcement is disabled."
            );
        }

        if (!dbContext.Database.IsRelational())
        {
            return new RlsRoleVerificationResult(
                Skipped: true,
                Provider: null,
                DatabasePrincipal: null,
                HasBypassPrivilege: false,
                Detail: "Non-relational EF Core provider (InMemory); database role verification skipped."
            );
        }

        var connection = dbContext.Database.GetDbConnection();
        var provider = RlsProviderSqlAdapter.ResolveProvider(connection, dbContext);
        if (provider is null)
        {
            return new RlsRoleVerificationResult(
                Skipped: true,
                Provider: null,
                DatabasePrincipal: null,
                HasBypassPrivilege: false,
                Detail: $"Database provider '{dbContext.Database.ProviderName ?? connection.GetType().Name}' does not support native RLS; role verification skipped."
            );
        }

        if (string.IsNullOrWhiteSpace(connection.ConnectionString))
        {
            return new RlsRoleVerificationResult(
                Skipped: true,
                Provider: provider,
                DatabasePrincipal: null,
                HasBypassPrivilege: false,
                Detail: "Database connection string is empty; role verification skipped."
            );
        }

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.HealthCheck,
            "Startup runtime database role RLS privilege verification",
            _logger
        );

        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            var result = provider.Value switch
            {
                DatabaseProvider.PostgreSql => await ProbePostgreSqlAsync(
                    connection,
                    cancellationToken
                ),
                DatabaseProvider.SqlServer => await ProbeSqlServerAsync(
                    connection,
                    cancellationToken
                ),
                DatabaseProvider.Oracle => await ProbeOracleAsync(connection, cancellationToken),
                _ => new RlsRoleVerificationResult(
                    Skipped: true,
                    Provider: provider,
                    DatabasePrincipal: null,
                    HasBypassPrivilege: false,
                    Detail: $"Unsupported provider '{provider}'."
                ),
            };

            if (!result.HasBypassPrivilege)
            {
                _logger.LogInformation(
                    "RLS runtime role verification passed: Provider={Provider}, Principal={Principal}, Detail={Detail}",
                    result.Provider,
                    result.DatabasePrincipal,
                    result.Detail
                );
                return result;
            }

            HandleUnrestrictedRole(result, opts);
            return result;
        }
        finally
        {
            if (shouldClose)
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }
    }

    private void HandleUnrestrictedRole(
        RlsRoleVerificationResult result,
        RowLevelSecurityOptions opts
    )
    {
        if (opts.EnforcementMode == RlsEnforcementMode.Audit)
        {
            _logger.LogWarning(
                "RLS AUDIT WARNING: Database runtime principal '{Principal}' on {Provider} has RLS-bypassing privileges ({Detail}). "
                    + "Switch Database:ConnectionString to a restricted runtime role (for example, 'scripe_app' with NOSUPERUSER NOBYPASSRLS) "
                    + "and place privileged DDL credentials in Database:MigrationConnectionString.",
                result.DatabasePrincipal,
                result.Provider,
                result.Detail
            );
            return;
        }

        var isDevelopment = _environment?.IsDevelopment() == true;
        if (isDevelopment && opts.AllowUnrestrictedRuntimeRoleInDevelopment)
        {
            _logger.LogWarning(
                "RLS DEVELOPMENT OVERRIDE: Database runtime principal '{Principal}' on {Provider} has RLS-bypassing privileges ({Detail}). "
                    + "Permitted only because Database:RowLevelSecurity:AllowUnrestrictedRuntimeRoleInDevelopment=true in Development. "
                    + "Run `scripe db rls setup-dev-role` to provision least-privilege 'scripe_app' and 'scripe_migrator' roles for full local RLS enforcement.",
                result.DatabasePrincipal,
                result.Provider,
                result.Detail
            );
            return;
        }

        var message =
            $"SECURITY FATAL: Database runtime principal '{result.DatabasePrincipal}' on {result.Provider} possesses "
            + $"RLS-bypassing privileges ({result.Detail}), which silently defeats database Row-Level Security. "
            + "Remediation: (1) Configure Database:ConnectionString with a least-privilege runtime role "
            + "(e.g., PostgreSQL 'scripe_app' with rolsuper=false/rolbypassrls=false, SQL Server non-sysadmin/non-db_owner login without ALTER ANY SECURITY POLICY, or Oracle user without EXEMPT ACCESS POLICY), "
            + "(2) move privileged migration/DDL credentials to Database:MigrationConnectionString, "
            + "or (3) for local Development only, explicitly set Database:RowLevelSecurity:AllowUnrestrictedRuntimeRoleInDevelopment=true.";

        _logger.LogCritical("{Message}", message);
        throw new InvalidOperationException(message);
    }

    private static async Task<RlsRoleVerificationResult> ProbePostgreSqlAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT current_user::text, r.rolsuper, r.rolbypassrls
            FROM pg_catalog.pg_roles r
            WHERE r.rolname = current_user;
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.PostgreSql,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve current_user in pg_catalog.pg_roles (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSuper = !reader.IsDBNull(1) && reader.GetBoolean(1);
        var bypassRls = !reader.IsDBNull(2) && reader.GetBoolean(2);
        var hasBypass = isSuper || bypassRls;

        var detail = hasBypass
            ? $"rolsuper={isSuper}, rolbypassrls={bypassRls}"
            : "rolsuper=false, rolbypassrls=false";

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.PostgreSql,
            DatabasePrincipal: principal,
            HasBypassPrivilege: hasBypass,
            Detail: detail
        );
    }

    private static async Task<RlsRoleVerificationResult> ProbeSqlServerAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT CAST(SUSER_SNAME() AS nvarchar(256)),
                   CAST(ISNULL(IS_SRVROLEMEMBER('sysadmin'), 0) AS int),
                   CAST(ISNULL(IS_MEMBER('db_owner'), 0) AS int),
                   CAST(ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY'), 0) AS int);
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.SqlServer,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve SUSER_SNAME() / sysadmin / db_owner / ALTER ANY SECURITY POLICY posture (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSysAdmin =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;
        var isDbOwner =
            !reader.IsDBNull(2)
            && Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 1;
        var canAlterPolicy =
            !reader.IsDBNull(3)
            && Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;
        var hasBypass = isSysAdmin || isDbOwner || canAlterPolicy;

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.SqlServer,
            DatabasePrincipal: principal,
            HasBypassPrivilege: hasBypass,
            Detail: $"sysadmin={isSysAdmin}, db_owner={isDbOwner}, alter_any_security_policy={canAlterPolicy}"
        );
    }

    private static async Task<RlsRoleVerificationResult> ProbeOracleAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT USER,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY'
                   ) THEN 1 ELSE 0 END
            FROM DUAL
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.Oracle,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve Oracle USER / SESSION_PRIVS (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var hasExempt =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.Oracle,
            DatabasePrincipal: principal,
            HasBypassPrivilege: hasExempt,
            Detail: hasExempt
                ? "SESSION_PRIVS contains EXEMPT ACCESS POLICY"
                : "EXEMPT ACCESS POLICY not granted"
        );
    }
}
