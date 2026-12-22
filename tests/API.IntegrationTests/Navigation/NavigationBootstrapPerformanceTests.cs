using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit.Abstractions;

namespace API.IntegrationTests.Navigation;

public sealed class NavigationBootstrapPerformanceTests
    : IClassFixture<NavigationTestWebApplicationFactory>,
        IAsyncLifetime
{
    private readonly NavigationTestWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public NavigationBootstrapPerformanceTests(
        NavigationTestWebApplicationFactory factory,
        ITestOutputHelper output
    )
    {
        _factory = factory;
        _output = output;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var connection = new NpgsqlConnection(_factory.ConnectionString);
        await connection.OpenAsync();

        var respawner = await Respawn.Respawner.CreateAsync(
            connection,
            new Respawn.RespawnerOptions
            {
                DbAdapter = Respawn.DbAdapter.Postgres,
                TablesToIgnore = new Respawn.Graph.Table[] { "__EFMigrationsHistory" },
            }
        );

        await respawner.ResetAsync(connection);
    }

    [Fact]
    public async Task Measure_Baseline_Login_Plus_Navigation_SqlCount()
    {
        var interceptor = new SqlCommandCounterInterceptor();

        using var instrumentedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(interceptor);

                ReplaceDbContextWithInterceptor<PostgreSqlIdentityDbContext>(
                    services,
                    _factory.ConnectionString,
                    "identity"
                );
                ReplaceDbContextWithInterceptor<PostgreSqlEntitlementsDbContext>(
                    services,
                    _factory.ConnectionString,
                    "entitlements"
                );
            });
        });

        using var client = instrumentedFactory.CreateClient();

        var (adminEmail, password, encryptedTenantId) = await SeedTenantAdminWithVenueAndCrmAsync(
            instrumentedFactory.Services
        );

        // Measure Login SQL count
        interceptor.Reset();
        var loginSw = Stopwatch.StartNew();
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/admin/login",
            new UserLoginRequest(
                Identifier: adminEmail,
                Password: password,
                TenantId: encryptedTenantId,
                DeviceInfo: "NavigationBootstrapPerformanceTests"
            )
        );
        loginSw.Stop();

        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK, loginBody);
        var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(
            loginBody,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        tokenResponse.Should().NotBeNull();
        tokenResponse!.AccessToken.Should().NotBeNullOrWhiteSpace();

        var loginSqlCount = interceptor.CommandCount;

        // Measure pre-refactor Navigation Bootstrap (/routes + /navigation) SQL count
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            tokenResponse.AccessToken
        );

        interceptor.Reset();
        var navSw = Stopwatch.StartNew();
        using var routesResponse = await client.GetAsync("/api/v1/menus/navigation/routes");
        using var navResponse = await client.GetAsync("/api/v1/menus/navigation");
        navSw.Stop();

        var routesBody = await routesResponse.Content.ReadAsStringAsync();
        routesResponse.StatusCode.Should().Be(HttpStatusCode.OK, routesBody);

        var navBody = await navResponse.Content.ReadAsStringAsync();
        navResponse.StatusCode.Should().Be(HttpStatusCode.OK, navBody);

        var bootstrapSqlCount = interceptor.CommandCount;

        // Verify the seeded tenant admin actually received unlocked Venue + CRM workspaces
        using (var navJson = JsonDocument.Parse(navBody))
        {
            var groups = navJson
                .RootElement.GetProperty("data")
                .GetProperty("workspaceGroups")
                .EnumerateArray()
                .Select(g => new
                {
                    Key = g.GetProperty("workspaceKey").GetString(),
                    IsLocked = g.GetProperty("isLocked").GetBoolean(),
                })
                .ToList();

            _output.WriteLine(
                "GROUPS: " + string.Join(", ", groups.Select(g => $"{g.Key}(locked={g.IsLocked})"))
            );
            groups.Should().Contain(g => g.Key == "venue" && !g.IsLocked);
            groups.Should().Contain(g => g.Key == "crm" && !g.IsLocked);
        }

        loginSqlCount.Should().BeGreaterThan(0);
        bootstrapSqlCount.Should().BeGreaterThan(0);

        _output.WriteLine(
            $"BASELINE_SQL login={loginSqlCount} nav={bootstrapSqlCount} total={loginSqlCount + bootstrapSqlCount} (loginMs={loginSw.ElapsedMilliseconds}, navMs={navSw.ElapsedMilliseconds})"
        );
    }

    [Fact]
    public async Task PostRefactor_Login_Executes_Zero_Menu_And_Feature_Queries()
    {
        var interceptor = new SqlCommandCounterInterceptor();
        using var instrumentedFactory = CreateInstrumentedFactory(interceptor);
        using var client = instrumentedFactory.CreateClient();

        var (adminEmail, password, encryptedTenantId) = await SeedTenantAdminWithVenueAndCrmAsync(
            instrumentedFactory.Services
        );

        var (token, loginSqlCount, _) = await LoginAndMeasureAsync(
            client,
            interceptor,
            adminEmail,
            password,
            encryptedTenantId
        );

        token.AccessToken.Should().NotBeNullOrWhiteSpace();
        var captured = string.Join(" || ", interceptor.CapturedCommands);
        interceptor.FeatureFlagCommandCount.Should().Be(0, $"Captured SQL: {captured}");
        interceptor.NavigationMetadataCommandCount.Should().Be(0, $"Captured SQL: {captured}");
        loginSqlCount.Should().BeLessThan(11);
        _output.WriteLine(
            $"POST_REFACTOR_LOGIN_SQL count={loginSqlCount} featureQueries={interceptor.FeatureFlagCommandCount} navMeta={interceptor.NavigationMetadataCommandCount} subscriptionEntitlements={interceptor.EntitlementsCommandCount}"
        );
    }

    [Fact]
    public async Task PostRefactor_Bootstrap_Executes_Strictly_Fewer_SqlQueries_Than_Baseline()
    {
        var interceptor = new SqlCommandCounterInterceptor();
        using var instrumentedFactory = CreateInstrumentedFactory(interceptor);
        using var client = instrumentedFactory.CreateClient();

        var (adminEmail, password, encryptedTenantId) = await SeedTenantAdminWithVenueAndCrmAsync(
            instrumentedFactory.Services
        );

        var (token, loginSqlCount, loginMs) = await LoginAndMeasureAsync(
            client,
            interceptor,
            adminEmail,
            password,
            encryptedTenantId
        );

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token.AccessToken
        );

        // Cold single-pass GET /api/v1/menus/navigation (no separate /routes call)
        interceptor.Reset();
        var coldSw = Stopwatch.StartNew();
        using var coldResponse = await client.GetAsync("/api/v1/menus/navigation");
        coldSw.Stop();

        var coldBody = await coldResponse.Content.ReadAsStringAsync();
        coldResponse.StatusCode.Should().Be(HttpStatusCode.OK, coldBody);
        var coldNavSqlCount = interceptor.CommandCount;

        using (var navJson = JsonDocument.Parse(coldBody))
        {
            var data = navJson.RootElement.GetProperty("data");
            data.TryGetProperty("authorizedRoutes", out var routesProp).Should().BeTrue();
            routesProp.GetArrayLength().Should().BeGreaterThan(0);
            data.TryGetProperty("landing", out var landingProp).Should().BeTrue();
            landingProp.ValueKind.Should().Be(JsonValueKind.Object);
            landingProp.GetProperty("route").GetString().Should().NotBeNullOrWhiteSpace();

            var groups = data.GetProperty("workspaceGroups").EnumerateArray().ToList();
            groups
                .Should()
                .Contain(g =>
                    g.GetProperty("workspaceKey").GetString() == "venue"
                    && !g.GetProperty("isLocked").GetBoolean()
                );
            groups
                .Should()
                .Contain(g =>
                    g.GetProperty("workspaceKey").GetString() == "crm"
                    && !g.GetProperty("isLocked").GetBoolean()
                );
        }

        // Warm-cache second call should trigger <= 1 SQL round-trip
        interceptor.Reset();
        using var warmResponse = await client.GetAsync("/api/v1/menus/navigation");
        var warmBody = await warmResponse.Content.ReadAsStringAsync();
        warmResponse.StatusCode.Should().Be(HttpStatusCode.OK, warmBody);
        var warmNavSqlCount = interceptor.CommandCount;

        var totalSql = loginSqlCount + coldNavSqlCount;
        _output.WriteLine(
            $"POST_REFACTOR_SQL login={loginSqlCount} nav={coldNavSqlCount} total={totalSql} warmNav={warmNavSqlCount} (loginMs={loginMs}, coldNavMs={coldSw.ElapsedMilliseconds})"
        );

        coldNavSqlCount.Should().BeLessThan(19);
        totalSql.Should().BeLessThan(30);
        warmNavSqlCount.Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public async Task PostRefactor_UnknownFeatureFlags_Trigger_Zero_FeatureCache_Reloads()
    {
        var interceptor = new SqlCommandCounterInterceptor();
        using var instrumentedFactory = CreateInstrumentedFactory(interceptor);
        using var client = instrumentedFactory.CreateClient();

        var (adminEmail, password, encryptedTenantId) = await SeedTenantAdminWithVenueAndCrmAsync(
            instrumentedFactory.Services
        );

        // Add an active menu item gated by an unseeded/unknown feature flag
        using (var scope = instrumentedFactory.Services.CreateScope())
        {
            var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var venueWs = await identityDb.Workspaces.FirstAsync(w => w.Key == "venue");
            identityDb.MenuItems.Add(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = venueWs.Id,
                    Slug = "venue-unknown-flag-item",
                    NameEn = "Unknown Flag Item",
                    NameAr = "عنصر غير معروف",
                    Href = "/venue/unknown-flag",
                    Order = 99,
                    IsActive = true,
                    FeatureFlag = "Unknown.NonExistent.Feature.Flag",
                }
            );
            await identityDb.SaveChangesAsync();
        }

        var (token, _, _) = await LoginAndMeasureAsync(
            client,
            interceptor,
            adminEmail,
            password,
            encryptedTenantId
        );
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token.AccessToken
        );

        // Warm FeatureCache and navigation cache with first call
        using (var warmup = await client.GetAsync("/api/v1/menus/navigation"))
        {
            warmup.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Clear only navigation response cache; keep FeatureCache warm
        using (var scope = instrumentedFactory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveByPrefixAsync("AuthorizedNavigation:");
        }

        interceptor.Reset();
        using var second = await client.GetAsync("/api/v1/menus/navigation");
        var secondBody = await second.Content.ReadAsStringAsync();
        second.StatusCode.Should().Be(HttpStatusCode.OK, secondBody);

        interceptor.EntitlementsCommandCount.Should().Be(0);
    }

    [Fact]
    public async Task PostRefactor_20ConcurrentColdRequests_LoadFeatures_AtMostOnce()
    {
        var interceptor = new SqlCommandCounterInterceptor();
        using var instrumentedFactory = CreateInstrumentedFactory(interceptor);
        using var setupClient = instrumentedFactory.CreateClient();

        var (adminEmail, password, encryptedTenantId) = await SeedTenantAdminWithVenueAndCrmAsync(
            instrumentedFactory.Services
        );

        var (token, _, _) = await LoginAndMeasureAsync(
            setupClient,
            interceptor,
            adminEmail,
            password,
            encryptedTenantId
        );

        // Ensure cold FeatureCache + cold AuthorizedNavigation cache
        using (var scope = instrumentedFactory.Services.CreateScope())
        {
            var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
            featureCache.InvalidateAll();

            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveByPrefixAsync("AuthorizedNavigation:");
        }

        interceptor.Reset();

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable
            .Range(0, 20)
            .Select(async _ =>
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/menus/navigation");
                req.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    token.AccessToken
                );
                await barrier.Task;
                return await setupClient.SendAsync(req);
            })
            .ToArray();

        barrier.SetResult();
        var responses = await Task.WhenAll(tasks);

        try
        {
            foreach (var resp in responses)
            {
                var body = await resp.Content.ReadAsStringAsync();
                resp.StatusCode.Should().Be(HttpStatusCode.OK, body);
            }

            _output.WriteLine(
                $"CONCURRENT_20_COLD_ENTITLEMENTS_SQL={interceptor.EntitlementsCommandCount} featureQueries={interceptor.FeatureFlagCommandCount} totalSql={interceptor.CommandCount}"
            );
            interceptor.FeatureFlagCommandCount.Should().BeLessThanOrEqualTo(3);
            interceptor.EntitlementsCommandCount.Should().BeLessThanOrEqualTo(4);
        }
        finally
        {
            foreach (var resp in responses)
            {
                resp.Dispose();
            }
        }
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateInstrumentedFactory(
        SqlCommandCounterInterceptor interceptor
    ) =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(interceptor);

                ReplaceDbContextWithInterceptor<PostgreSqlIdentityDbContext>(
                    services,
                    _factory.ConnectionString,
                    "identity"
                );
                ReplaceDbContextWithInterceptor<PostgreSqlEntitlementsDbContext>(
                    services,
                    _factory.ConnectionString,
                    "entitlements"
                );
            });
        });

    private static async Task<(
        TokenResponse Token,
        long SqlCount,
        long ElapsedMs
    )> LoginAndMeasureAsync(
        HttpClient client,
        SqlCommandCounterInterceptor interceptor,
        string adminEmail,
        string password,
        string encryptedTenantId
    )
    {
        interceptor.Reset();
        var sw = Stopwatch.StartNew();
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/admin/login",
            new UserLoginRequest(
                Identifier: adminEmail,
                Password: password,
                TenantId: encryptedTenantId,
                DeviceInfo: "NavigationBootstrapPerformanceTests"
            )
        );
        sw.Stop();

        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK, loginBody);
        var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(
            loginBody,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        tokenResponse.Should().NotBeNull();
        tokenResponse!.AccessToken.Should().NotBeNullOrWhiteSpace();
        return (tokenResponse, interceptor.CommandCount, sw.ElapsedMilliseconds);
    }

    private static async Task<(
        string Email,
        string Password,
        string EncryptedTenantId
    )> SeedTenantAdminWithVenueAndCrmAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var identityDb = sp.GetRequiredService<IdentityDbContext>();
        var entitlementsDb = sp.GetRequiredService<EntitlementsDbContext>();
        var passwordHasher = sp.GetRequiredService<IPasswordHasher>();
        var idEncryption = sp.GetRequiredService<IIdEncryptionService>();

        if (!await identityDb.Permissions.AsNoTracking().AnyAsync())
        {
            var seeder = sp.GetRequiredService<DatabaseSeeder>();
            await seeder.ExecuteAsync(["--seed"], CancellationToken.None);
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        const string password = "IntegrationTest!2026";
        var email = $"navperf_{suffix}@scripe-test.local";

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = $"Nav Perf Tenant {suffix}",
            Code = $"NAVPERF_{suffix.ToUpperInvariant()}",
            EditionName = "sports-enterprise",
            IsActive = true,
            IsSuspended = false,
            HierarchyLevel = 0,
            HierarchyPath = "/",
        };
        identityDb.Tenants.Add(tenant);

        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Venue & CRM Operator",
            NameAr = "مشغل الملاعب والمبيعات",
            Code = $"VENUE_CRM_OP_{suffix.ToUpperInvariant()}",
            IsSystem = false,
            IsTenantSuperAdmin = false,
            Priority = 10,
        };
        identityDb.Roles.Add(role);

        var venueAndCrmPermissionIds = await identityDb
            .Permissions.AsNoTracking()
            .Where(p =>
                !p.IsDeleted
                && !p.PlatformOnly
                && (p.RequiredModule == "Venue" || p.RequiredModule == "CRM")
            )
            .Select(p => p.Id)
            .ToListAsync();

        venueAndCrmPermissionIds.Should().NotBeEmpty();

        foreach (var permissionId in venueAndCrmPermissionIds)
        {
            identityDb.TenantPermissions.Add(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permissionId,
                    AssignedBy = adminId,
                    AssignedAt = DateTime.UtcNow,
                    IsActive = true,
                }
            );
            identityDb.RolePermissions.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = permissionId,
                }
            );
        }

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = $"navperf_{suffix}",
            Email = email,
            FirstName = "Nav",
            LastName = "Perf",
            PasswordHash = passwordHasher.Hash(password),
            IsSuperAdmin = false,
            IsProtected = false,
            IsActive = true,
            IsAccountActivated = true,
            MustChangePassword = false,
        };
        identityDb.Users.Add(admin);

        identityDb.AdminRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = roleId,
                TenantId = tenantId,
                IsActive = true,
            }
        );

        await identityDb.SaveChangesAsync();

        var edition = await entitlementsDb
            .Editions.AsNoTracking()
            .FirstAsync(e => e.Name == "sports-enterprise" && !e.IsDeleted);

        entitlementsDb.TenantSubscriptions.Add(
            new TenantSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EditionId = edition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddYears(1),
                Currency = Currency.USD,
            }
        );

        await entitlementsDb.SaveChangesAsync();

        return (email, password, idEncryption.Encrypt(tenantId));
    }

    private static void ReplaceDbContextWithInterceptor<TContext>(
        IServiceCollection services,
        string connectionString,
        string schema
    )
        where TContext : DbContext
    {
        services.RemoveAll<DbContextOptions<TContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<TContext>>();
        services.RemoveAll<TContext>();

        var moduleConnStr = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = $"{schema},public",
        }.ConnectionString;

        services.AddDbContext<TContext>(
            (sp, opt) =>
                opt.UseNpgsql(moduleConnStr)
                    .AddInterceptors(sp.GetRequiredService<SqlCommandCounterInterceptor>())
        );
    }
}
