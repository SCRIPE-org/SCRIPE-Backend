using System.Net.Http.Json;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Full real-host <see cref="WebApplicationFactory{TEntryPoint}"/> binding the entire SCRIPE API
/// pipeline to dual-role PostgreSQL 18.6 (<c>scripe_app</c> runtime + <c>scripe_migrator</c> migrations/DDL),
/// with <c>EnableRetryOnFailure = true</c>, real PostgreSQL Hangfire storage, <c>Enforce</c> RLS,
/// <c>VerifyRuntimeRoleOnStartup = true</c>, and startup seeding enabled.
/// </summary>
public sealed class RlsDualRoleHttpWebApplicationFactory : TestWebApplicationFactory
{
    private readonly string? _appConn = Environment.GetEnvironmentVariable(
        RlsPostgreSqlFixture.AppConnectionVariable
    );
    private readonly string? _migratorConn = Environment.GetEnvironmentVariable(
        RlsPostgreSqlFixture.MigratorConnectionVariable
    );
    private readonly Dictionary<string, string?> _originalEnv = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _authLock = new(1, 1);

    private string _superAdminPassword = "IntegrationTest!2026";
    private TokenResponse? _cachedSuperAdminSession;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_appConn) && !string.IsNullOrWhiteSpace(_migratorConn);

    public HttpClient? ApiClient { get; private set; }
    public bool SeederExecuted { get; private set; }
    public string RefreshCookieName { get; private set; } = "scripe_refresh_token";

    protected override string EffectiveConnectionString => _appConn!;
    protected override string EffectiveMigrationConnectionString => _migratorConn!;
    protected override bool EffectiveUsesDualRoleRls => true;
    protected override bool ShouldStartDefaultContainer => false;
    protected override bool EnableRetryOnFailure => true;
    protected override bool EnableBackgroundJobs => true;
    protected override bool SeedDatabaseOnStartup => true;
    protected override bool VerifyRuntimeRoleOnStartup => true;

    public override async Task InitializeAsync()
    {
        if (!IsConfigured)
        {
            return;
        }

        RlsPostgreSqlFixture.ValidateLoopbackScratchPostgreSqlConnection(
            _appConn!,
            RlsPostgreSqlFixture.AppConnectionVariable
        );
        RlsPostgreSqlFixture.ValidateLoopbackScratchPostgreSqlConnection(
            _migratorConn!,
            RlsPostgreSqlFixture.MigratorConnectionVariable
        );

        ApplyTestEnvironmentVariables();

        // Boot full API pipeline once (triggers PostBuildInitialization, Hangfire PostgreSQL DDL, and RlsRuntimeRoleVerifier).
        ApiClient = CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = false,
            }
        );

        // Execute DatabaseSeeder (--seed) via MigrationConnectionString + SystemSeeder RLS elevation.
        await using var scope = Services.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.ExecuteAsync(["--seed"], CancellationToken.None);
        SeederExecuted = true;
    }

    public async Task<TokenResponse> EnsureAuthenticatedSuperAdminAsync(
        CancellationToken ct = default
    )
    {
        if (!IsConfigured || ApiClient is null)
        {
            throw new InvalidOperationException(
                "RlsDualRoleHttpWebApplicationFactory is not configured."
            );
        }

        await _authLock.WaitAsync(ct);
        try
        {
            if (_cachedSuperAdminSession is not null)
            {
                return _cachedSuperAdminSession;
            }

            const string rotatedPassword = "RlsE2e!StrongPass#2026";
            var loginResp = await SendSuperAdminLoginAsync(ApiClient, _superAdminPassword, ct);
            if (
                loginResp.StatusCode == System.Net.HttpStatusCode.Unauthorized
                && !string.Equals(_superAdminPassword, rotatedPassword, StringComparison.Ordinal)
            )
            {
                // Another IClassFixture<RlsDualRoleHttpWebApplicationFactory> class in the same
                // database collection may already have rotated the seeded superadmin password.
                loginResp.Dispose();
                loginResp = await SendSuperAdminLoginAsync(ApiClient, rotatedPassword, ct);
                if (loginResp.IsSuccessStatusCode)
                {
                    _superAdminPassword = rotatedPassword;
                }
            }

            loginResp.EnsureSuccessStatusCode();
            var loginCookie = ExtractRefreshTokenCookiePair(loginResp);
            if (loginCookie is not null)
                RefreshCookieName = loginCookie.Value.Name;
            var token = await loginResp.Content.ReadFromJsonAsync<TokenResponse>(
                cancellationToken: ct
            )
                ?? throw new InvalidOperationException(
                    "SuperAdmin login returned empty TokenResponse."
                );
            if (loginCookie is not null)
                token = token with { RefreshToken = loginCookie.Value.Value };

            if (token.MustChangePassword)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/force-change-password"
                );
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer",
                    token.AccessToken
                );
                if (loginCookie is not null)
                    req.Headers.TryAddWithoutValidation(
                        "Cookie",
                        $"{RefreshCookieName}={loginCookie.Value.Value}"
                    );
                AddMutationSecurityHeaders(req);
                req.Content = JsonContent.Create(
                    new ForceChangePasswordRequest(
                        rotatedPassword,
                        rotatedPassword,
                        token.RefreshToken
                    )
                );

                var changeResp = await ApiClient.SendAsync(req, ct);
                if (!changeResp.IsSuccessStatusCode)
                    throw new HttpRequestException(
                        $"ForceChangePassword failed {(int)changeResp.StatusCode}: {await changeResp.Content.ReadAsStringAsync(ct)}"
                    );

                var rotatedCookie = ExtractRefreshTokenCookiePair(changeResp);
                token = await changeResp.Content.ReadFromJsonAsync<TokenResponse>(
                    cancellationToken: ct
                )
                    ?? throw new InvalidOperationException(
                        "ForceChangePassword returned empty TokenResponse."
                    );
                if (rotatedCookie is not null)
                {
                    RefreshCookieName = rotatedCookie.Value.Name;
                    token = token with { RefreshToken = rotatedCookie.Value.Value };
                }
                _superAdminPassword = rotatedPassword;
            }

            _cachedSuperAdminSession = token;
            return token;
        }
        finally
        {
            _authLock.Release();
        }
    }

    private static async Task<HttpResponseMessage> SendSuperAdminLoginAsync(
        HttpClient client,
        string password,
        CancellationToken ct
    )
    {
        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/admin/login");
        AddMutationSecurityHeaders(loginReq);
        loginReq.Content = JsonContent.Create(
            new AdminLoginRequest(
                Identifier: "superadmin",
                Password: password,
                TenantId: null,
                DeviceInfo: "rls-e2e-suite",
                IsPlatformAdmin: true
            )
        );
        return await client.SendAsync(loginReq, ct);
    }

    public static string? ExtractRefreshTokenCookie(HttpResponseMessage response) =>
        ExtractRefreshTokenCookiePair(response)?.Value;

    public static (string Name, string Value)? ExtractRefreshTokenCookiePair(
        HttpResponseMessage response
    )
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            return null;
        foreach (var header in setCookies)
        {
            var eqIdx = header.IndexOf('=');
            if (eqIdx <= 0)
                continue;
            var name = header[..eqIdx].Trim();
            if (!name.EndsWith("_refresh_token", StringComparison.OrdinalIgnoreCase))
                continue;
            var end = header.IndexOf(';', eqIdx + 1);
            var raw = end >= 0 ? header[(eqIdx + 1)..end] : header[(eqIdx + 1)..];
            return string.IsNullOrWhiteSpace(raw) ? null : (name, Uri.UnescapeDataString(raw));
        }
        return null;
    }

    public async Task EnsureSuperAdminTenantContextGrantAsync(
        RlsPostgreSqlFixture dbFixture,
        Guid tenantId
    )
    {
        await using var idMig = dbFixture.CreateMigratorContext<PostgreSqlIdentityDbContext>();
        var superAdminId = await idMig
            .Admins.IgnoreQueryFilters()
            .Where(a => !a.IsDeleted && !a.TenantId.HasValue && a.Username == "superadmin")
            .Select(a => a.Id)
            .SingleAsync();
        if (
            await idMig
                .OperationalScopeGrants.IgnoreQueryFilters()
                .AnyAsync(g =>
                    g.AdminId == superAdminId
                    && g.TenantId == tenantId
                    && !g.IsRevoked
                    && !g.IsDeleted
                    && g.TargetKind == OperationalScopeTargetKind.TenantContext
                )
        )
            return;
        var grantorId = await idMig
            .Admins.IgnoreQueryFilters()
            .Where(a => !a.IsDeleted && a.TenantId == tenantId)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync()
            ?? superAdminId;
        idMig.OperationalScopeGrants.Add(
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = superAdminId,
                TenantId = tenantId,
                TargetKind = OperationalScopeTargetKind.TenantContext,
                TargetId = tenantId,
                GrantedAt = DateTime.UtcNow.AddMinutes(-1),
                ExpiresAt = DateTime.UtcNow.AddHours(1),
                Reason = "Live HTTP drill-down acceptance check",
                GrantedByAdminId = grantorId,
            }
        );
        await idMig.SaveChangesAsync();
    }

    public static void AddMutationSecurityHeaders(HttpRequestMessage request)
    {
        request.Headers.TryAddWithoutValidation("Origin", "http://localhost:3000");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
        request.Headers.TryAddWithoutValidation(
            "X-Request-Timestamp",
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
        );
        request.Headers.TryAddWithoutValidation("X-Request-Nonce", Guid.NewGuid().ToString());
    }

    public override async Task DisposeAsync()
    {
        ApiClient?.Dispose();
        _authLock.Dispose();
        await base.DisposeAsync();
        RestoreEnvironmentVariables();
    }

    protected override string ModuleConnectionString(string connectionString, string moduleName) =>
        connectionString;

    protected override void ConfigureAdditionalSettings(IWebHostBuilder builder)
    {
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("Cors:AllowedOrigins:1", "https://admin.scripe.org");
        builder.UseSetting("Cors:AllowedOrigins:2", "https://auth.scripe.org");
        builder.UseSetting("BackgroundJobs:Enabled", "true");
        builder.UseSetting("BackgroundJobs:Provider", "Hangfire");
        builder.UseSetting("BackgroundJobs:Hangfire:UseInMemoryStorage", "false");
        builder.UseSetting("Database:Mode", "Single");
        builder.UseSetting("Database:Provider", "PostgreSql");
        builder.UseSetting("Database:ConnectionString", _appConn);
        builder.UseSetting("Database:MigrationConnectionString", _migratorConn);
        builder.UseSetting("Database:EnableRetryOnFailure", "true");
        builder.UseSetting("Database:RowLevelSecurity:Enabled", "true");
        builder.UseSetting("Database:RowLevelSecurity:EnforcementMode", "Enforce");
        builder.UseSetting("Database:RowLevelSecurity:VerifyRuntimeRoleOnStartup", "true");
        builder.UseSetting(
            "Database:RowLevelSecurity:AllowUnrestrictedRuntimeRoleInDevelopment",
            "false"
        );
        builder.UseSetting("Email:Mode", "Dev");
        builder.UseSetting("Email:Provider", "Dev");
        builder.UseSetting("Sms:Mode", "Dev");
        builder.UseSetting("Cache:Mode", "InMemory");
        builder.UseSetting("DistributedLock:Provider", "InMemory");
        builder.UseSetting("EventBus:Provider", "InMemory");
    }

    private void ApplyTestEnvironmentVariables()
    {
        SetEnv("SCRIPE_Cors__AllowedOrigins__0", "http://localhost:3000");
        SetEnv("SCRIPE_Cors__AllowedOrigins__1", "https://admin.scripe.org");
        SetEnv("SCRIPE_Cors__AllowedOrigins__2", "https://auth.scripe.org");
        SetEnv("SCRIPE_Database__Mode", "Single");
        SetEnv("SCRIPE_Database__Provider", "PostgreSql");
        SetEnv("SCRIPE_Database__ConnectionString", _appConn!);
        SetEnv("SCRIPE_Database__MigrationConnectionString", _migratorConn!);
        SetEnv("SCRIPE_Database__EnableRetryOnFailure", "true");
        SetEnv("SCRIPE_Database__RowLevelSecurity__Enabled", "true");
        SetEnv("SCRIPE_Database__RowLevelSecurity__EnforcementMode", "Enforce");
        SetEnv("SCRIPE_Database__RowLevelSecurity__VerifyRuntimeRoleOnStartup", "true");
        SetEnv(
            "SCRIPE_Database__RowLevelSecurity__AllowUnrestrictedRuntimeRoleInDevelopment",
            "false"
        );
        SetEnv("SCRIPE_BackgroundJobs__Enabled", "true");
        SetEnv("SCRIPE_BackgroundJobs__Provider", "Hangfire");
        SetEnv("SCRIPE_BackgroundJobs__Hangfire__UseInMemoryStorage", "false");
        SetEnv("SCRIPE_SeedDatabase__Enabled", "true");
        SetEnv("SCRIPE_SeedDatabase__SuperAdminInitialPassword", _superAdminPassword);
        SetEnv("SCRIPE_SeedDatabase__ScripeTenantAdminInitialPassword", "IntegrationTest!2026");
        SetEnv("SCRIPE_Email__Mode", "Dev");
        SetEnv("SCRIPE_Email__Provider", "Dev");
        SetEnv("SCRIPE_Sms__Mode", "Dev");
        SetEnv("SCRIPE_Cache__Mode", "InMemory");
        SetEnv("SCRIPE_DistributedLock__Provider", "InMemory");
        SetEnv("SCRIPE_EventBus__Provider", "InMemory");
        SetEnv(
            "SCRIPE_Jwt__Secret",
            "rls-e2e-jwt-signing-secret-key-at-least-64-characters-long-0123456789"
        );
        SetEnv("SCRIPE_IdEncryption__Key", "rls-e2e-id-encryption-secret-key-at-least-32-chars");
        SetEnv("SCRIPE_Csrf__Secret", "rls-e2e-csrf-secret-key-at-least-32-characters-long");
        SetEnv(
            "SCRIPE_Verification__VerifierKey",
            "rls-e2e-otp-verifier-secret-key-at-least-32-chars"
        );
        SetEnv(
            "SCRIPE_SignupSecurity__HmacKey",
            "rls-e2e-signup-hmac-secret-key-at-least-32-chars"
        );
    }

    private void SetEnv(string key, string value)
    {
        if (!_originalEnv.ContainsKey(key))
        {
            _originalEnv[key] = Environment.GetEnvironmentVariable(key);
        }

        Environment.SetEnvironmentVariable(key, value);
    }

    private void RestoreEnvironmentVariables()
    {
        foreach (var (key, value) in _originalEnv)
        {
            Environment.SetEnvironmentVariable(key, value);
        }

        _originalEnv.Clear();
    }
}
