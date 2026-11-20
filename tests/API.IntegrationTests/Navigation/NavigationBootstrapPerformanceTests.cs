using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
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
            new AdminLoginRequest(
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

    private static async Task<(string Email, string Password, string EncryptedTenantId)> SeedTenantAdminWithVenueAndCrmAsync(
        IServiceProvider services
    )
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

        var admin = new Admin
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
        identityDb.Admins.Add(admin);

        identityDb.AdminRoles.Add(
            new AdminRole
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

        services.AddDbContext<TContext>((sp, opt) =>
            opt.UseNpgsql(moduleConnStr)
                .AddInterceptors(sp.GetRequiredService<SqlCommandCounterInterceptor>())
        );
    }
}
