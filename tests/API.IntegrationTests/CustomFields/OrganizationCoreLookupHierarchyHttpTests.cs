using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Search;
using Hrms.Domain.Entities;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence;
using Respawn;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Exercises the registered lookup controller, registry, production DataScopeService,
/// production tenant hierarchy resolver, and OrganizationCore PostgreSQL repositories together.
/// Only authentication and the server-side permission cache are replaced with deterministic test seams.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class OrganizationCoreLookupHierarchyHttpTests : IAsyncLifetime
{
    private readonly TestWebApplicationFactory _databaseFactory;
    private readonly WebApplicationFactory<Program> _apiFactory;
    private HttpClient _client = null!;
    private Respawner _respawner = null!;

    public OrganizationCoreLookupHierarchyHttpTests(TestWebApplicationFactory factory)
    {
        _databaseFactory = factory;
        _apiFactory = factory.WithWebHostBuilder(builder =>
        {
            // The API's global exception middleware includes the exception message only in
            // Development. Keeping that detail in this isolated test host makes a failing real
            // HTTP assertion diagnosable without weakening the production response.
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAdminPermissionCache>();
                services.AddSingleton<IAdminPermissionCache, LookupPermissionCache>();
                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = LookupAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = LookupAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, LookupAuthenticationHandler>(
                        LookupAuthenticationHandler.SchemeName,
                        _ => { }
                    );
            });
        });
    }

    public async Task InitializeAsync()
    {
        _client = _apiFactory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );

        await using var connection = new NpgsqlConnection(_databaseFactory.ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(
            connection,
            new RespawnerOptions
            {
                DbAdapter = DbAdapter.Postgres,
                TablesToIgnore = [new Respawn.Graph.Table("__EFMigrationsHistory")],
            }
        );
        await _respawner.ResetAsync(connection);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        _apiFactory.Dispose();

        await using var connection = new NpgsqlConnection(_databaseFactory.ConnectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    [Fact]
    public async Task Search_endpoint_serializes_candidate_window_truncation_signal()
    {
        var tenantId = Guid.NewGuid();
        var hierarchyPath = $"/{tenantId:D}/";
        var adminId = LookupPermissionCache.GrantedAdminId;
        var suffix = Guid.NewGuid().ToString("N");
        var search = $"Bounded Candidate {suffix}";
        var rows = Enumerable
            .Range(0, 501)
            .Select(index => NewBranch(tenantId, $"{search} {index:D3}"))
            .ToArray();

        await using (var scope = _apiFactory.Services.CreateAsyncScope())
        {
            var identity =
                scope.ServiceProvider.GetRequiredService<Identity.Infrastructure.Persistence.IdentityDbContext>();
            var organization =
                scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();

            identity.Tenants.Add(
                NewTenant(tenantId, adminId, "lookup-overflow", hierarchyPath, null, 0)
            );
            await identity.SaveChangesAsync();

            organization.AddRange(
                rows.SelectMany(row =>
                    new object[] { row.LegalEntity, row.BusinessUnit, row.Branch }
                )
            );
            await organization.SaveChangesAsync();
        }

        using var request = SearchRequest(tenantId, hierarchyPath, search, hierarchy: false);
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.True(root.GetProperty("mayHaveMoreResults").GetBoolean());
        Assert.Equal(500, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(20, root.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Search_endpoint_uses_real_hierarchy_scope_before_count_and_results()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var siblingId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var parentPath = $"/{parentId:D}/";
        var childPath = $"{parentPath}{childId:D}/";
        var suffix = $"lookup-{Guid.NewGuid():N}";
        var multilingualSuffix = $"search-{Guid.NewGuid():N}";
        var rows = new[]
        {
            NewBranch(parentId, $"Parent {suffix}"),
            NewBranch(childId, $"Child {suffix}"),
            NewBranch(siblingId, $"Sibling {suffix}"),
            NewBranch(null, $"Platform {suffix}"),
            NewBranch(parentId, $"إِدارة القاهرة Café {multilingualSuffix}"),
            NewBranch(parentId, $"Cairo Sports Branch {multilingualSuffix}"),
        };
        var teams = new[]
        {
            NewTeam(parentId, $"Parent team {suffix}", rows[0].Branch),
            NewTeam(childId, $"Child team {suffix}", rows[1].Branch),
            NewTeam(siblingId, $"Sibling team {suffix}", rows[2].Branch),
            NewTeam(null, $"Platform team {suffix}", rows[3].Branch),
        };

        await using (var scope = _apiFactory.Services.CreateAsyncScope())
        {
            var identity =
                scope.ServiceProvider.GetRequiredService<Identity.Infrastructure.Persistence.IdentityDbContext>();
            var organization =
                scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();

            identity.Tenants.AddRange(
                NewTenant(parentId, adminId, "lookup-parent", parentPath, null, 0),
                NewTenant(childId, adminId, "lookup-child", childPath, parentId, 1),
                NewTenant(siblingId, adminId, "lookup-sibling", $"/{siblingId:D}/", null, 0)
            );
            await identity.SaveChangesAsync();

            organization.AddRange(
                rows.SelectMany(row =>
                    new object[] { row.LegalEntity, row.BusinessUnit, row.Branch }
                )
            );
            organization.AddRange(
                teams.SelectMany(team => new object[] { team.Department, team.Team })
            );
            await organization.SaveChangesAsync();
        }

        using var ownRequest = SearchRequest(parentId, parentPath, suffix, hierarchy: false);
        using var ownResponse = await _client.SendAsync(ownRequest);
        var own = await ReadPageAsync(ownResponse);
        Assert.Equal(1, own.TotalCount);
        Assert.Equal([$"Parent {suffix}"], own.Names);

        using var arabicSearchRequest = SearchRequest(
            parentId,
            parentPath,
            $"ادارة القاهرة cafe {multilingualSuffix}",
            hierarchy: false
        );
        using var arabicSearchResponse = await _client.SendAsync(arabicSearchRequest);
        var arabicSearch = await ReadPageAsync(arabicSearchResponse);
        Assert.Equal(1, arabicSearch.TotalCount);
        Assert.Equal([$"إِدارة القاهرة Café {multilingualSuffix}"], arabicSearch.Names);

        using var fuzzySearchRequest = SearchRequest(
            parentId,
            parentPath,
            $"Cairp Sports Branch {multilingualSuffix}",
            hierarchy: false
        );
        using var fuzzySearchResponse = await _client.SendAsync(fuzzySearchRequest);
        var fuzzySearch = await ReadPageAsync(fuzzySearchResponse);
        Assert.Equal(1, fuzzySearch.TotalCount);
        Assert.Equal([$"Cairo Sports Branch {multilingualSuffix}"], fuzzySearch.Names);

        using var hierarchyRequest = SearchRequest(parentId, parentPath, suffix, hierarchy: true);
        using var hierarchyResponse = await _client.SendAsync(hierarchyRequest);
        var hierarchy = await ReadPageAsync(hierarchyResponse);
        Assert.Equal(2, hierarchy.TotalCount);
        Assert.Equal(
            [$"Child {suffix}", $"Parent {suffix}"],
            hierarchy.Names.Order(StringComparer.Ordinal)
        );

        using var ownTeamsRequest = SearchRequest(
            parentId,
            parentPath,
            suffix,
            hierarchy: false,
            entityTypeKey: "organization.team"
        );
        using var ownTeamsResponse = await _client.SendAsync(ownTeamsRequest);
        var ownTeams = await ReadPageAsync(ownTeamsResponse);
        Assert.Equal(1, ownTeams.TotalCount);
        Assert.Equal([$"Parent team {suffix}"], ownTeams.Names);

        using var hierarchyTeamsRequest = SearchRequest(
            parentId,
            parentPath,
            suffix,
            hierarchy: true,
            entityTypeKey: "organization.team"
        );
        using var hierarchyTeamsResponse = await _client.SendAsync(hierarchyTeamsRequest);
        var hierarchyTeams = await ReadPageAsync(hierarchyTeamsResponse);
        Assert.Equal(2, hierarchyTeams.TotalCount);
        Assert.Equal(
            [$"Child team {suffix}", $"Parent team {suffix}"],
            hierarchyTeams.Names.Order(StringComparer.Ordinal)
        );

        var parentBranch = rows[0].Branch;
        var childBranch = rows[1].Branch;
        var siblingBranch = rows[2].Branch;
        var platformBranch = rows[3].Branch;
        using var ownParentResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, parentBranch.Id, hierarchy: false)
        );
        Assert.Equal(HttpStatusCode.OK, ownParentResponse.StatusCode);

        using var ownChildResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, childBranch.Id, hierarchy: false)
        );
        using var hierarchyChildResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, childBranch.Id, hierarchy: true)
        );
        using var hierarchySiblingResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, siblingBranch.Id, hierarchy: true)
        );
        using var hierarchyPlatformResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, platformBranch.Id, hierarchy: true)
        );
        using var hierarchyMissingResponse = await _client.SendAsync(
            ResolveRequest(parentId, parentPath, Guid.NewGuid(), hierarchy: true)
        );

        Assert.Equal(HttpStatusCode.NotFound, ownChildResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, hierarchyChildResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hierarchySiblingResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hierarchyPlatformResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hierarchyMissingResponse.StatusCode);
        var missingBody = await hierarchyMissingResponse.Content.ReadAsStringAsync();
        Assert.Equal(missingBody, await ownChildResponse.Content.ReadAsStringAsync());
        Assert.Equal(missingBody, await hierarchySiblingResponse.Content.ReadAsStringAsync());
        Assert.Equal(missingBody, await hierarchyPlatformResponse.Content.ReadAsStringAsync());

        using var hierarchyChildTeamResponse = await _client.SendAsync(
            ResolveRequest(
                parentId,
                parentPath,
                teams[1].Team.Id,
                hierarchy: true,
                entityTypeKey: "organization.team"
            )
        );
        Assert.Equal(HttpStatusCode.OK, hierarchyChildTeamResponse.StatusCode);

        using var deniedSearchResponse = await _client.SendAsync(
            SearchRequest(
                parentId,
                parentPath,
                suffix,
                hierarchy: false,
                LookupPermissionCache.DeniedAdminId
            )
        );
        Assert.Equal(HttpStatusCode.Forbidden, deniedSearchResponse.StatusCode);

        using var restrictedSearchResponse = await _client.SendAsync(
            SearchRequest(
                parentId,
                parentPath,
                suffix,
                hierarchy: false,
                LookupPermissionCache.RestrictedAdminId
            )
        );
        var restrictedSearch = await ReadPageAsync(restrictedSearchResponse);
        Assert.Equal(0, restrictedSearch.TotalCount);
        Assert.Empty(restrictedSearch.Names);

        using var restrictedResolveResponse = await _client.SendAsync(
            ResolveRequest(
                parentId,
                parentPath,
                parentBranch.Id,
                hierarchy: false,
                LookupPermissionCache.RestrictedAdminId
            )
        );
        Assert.Equal(HttpStatusCode.NotFound, restrictedResolveResponse.StatusCode);
        Assert.Equal(missingBody, await restrictedResolveResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Search_and_resolve_do_not_disclose_fls_hidden_email_for_identity_admins_users_or_hrms()
    {
        var tenantId = Guid.NewGuid();
        var hierarchyPath = $"/{tenantId:D}/";
        var foreignTenantId = Guid.NewGuid();
        var foreignHierarchyPath = $"/{foreignTenantId:D}/";
        var identityProbe = $"identity-fls-{Guid.NewGuid():N}@bücher.test";
        var identityProbeAsciiDomain = identityProbe.Replace(
            "bücher.test",
            "xn--bcher-kva.test",
            StringComparison.Ordinal
        );
        var foreignIdentityProbe = $"foreign-identity-fls-{Guid.NewGuid():N}@example.test";
        var adminProbe = $"admin-fls-{Guid.NewGuid():N}@bücher.test";
        var adminProbeAsciiDomain = adminProbe.Replace(
            "bücher.test",
            "xn--bcher-kva.test",
            StringComparison.Ordinal
        );
        var foreignAdminProbe = $"foreign-admin-{Guid.NewGuid():N}@example.test";
        var platformAdminProbe = $"platform-admin-{Guid.NewGuid():N}@example.test";
        var staffProbe = $"hrms-fls-{Guid.NewGuid():N}@bücher.de";
        var staffProbeAsciiDomain = staffProbe.Replace(
            "bücher.de",
            "xn--bcher-kva.de",
            StringComparison.Ordinal
        );
        var foreignStaffProbe = $"foreign-hrms-fls-{Guid.NewGuid():N}@example.test";
        var tenant = NewTenant(
            tenantId,
            LookupPermissionCache.GrantedAdminId,
            $"lookup-fls-{Guid.NewGuid():N}",
            hierarchyPath,
            parentId: null,
            level: 0
        );
        var foreignTenant = NewTenant(
            foreignTenantId,
            LookupPermissionCache.GrantedAdminId,
            $"lookup-fls-foreign-{Guid.NewGuid():N}",
            foreignHierarchyPath,
            parentId: null,
            level: 0
        );
        var user = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Tenant = tenant,
            Username = $"lookup-{Guid.NewGuid():N}",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic",
            LastName = "Identity",
            Email = identityProbe,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var foreignUser = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Tenant = foreignTenant,
            Username = $"foreign-user-{Guid.NewGuid():N}",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Foreign",
            LastName = "Identity",
            Email = foreignIdentityProbe,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Tenant = tenant,
            Username = $"lookup-admin-{Guid.NewGuid():N}",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Synthetic",
            LastName = "Admin",
            Email = adminProbe,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var foreignAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            Tenant = foreignTenant,
            Username = $"foreign-admin-{Guid.NewGuid():N}",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Foreign",
            LastName = "Admin",
            Email = foreignAdminProbe,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = $"platform-admin-{Guid.NewGuid():N}",
            PasswordHash = "synthetic-test-hash",
            FirstName = "Platform",
            LastName = "Admin",
            Email = platformAdminProbe,
            IsSuperAdmin = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Synthetic",
            LastName = "Staff",
            Email = staffProbe,
            JobTitle = "Synthetic role",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var foreignStaff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            FirstName = "Foreign",
            LastName = "Staff",
            Email = foreignStaffProbe,
            JobTitle = "Synthetic foreign role",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };
        var foreignTenantDuplicateEmail = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = foreignTenantId,
            FirstName = "Foreign",
            LastName = "DuplicateEmail",
            Email = staffProbe,
            JobTitle = "Synthetic foreign duplicate email",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
        };

        await using (var scope = _apiFactory.Services.CreateAsyncScope())
        {
            var identity =
                scope.ServiceProvider.GetRequiredService<Identity.Infrastructure.Persistence.IdentityDbContext>();
            identity.Tenants.AddRange(tenant, foreignTenant);
            identity.CustomerAccounts.AddRange(user, foreignUser);
            identity.Users.AddRange(admin, foreignAdmin, platformAdmin);
            await identity.SaveChangesAsync();

            var hrms =
                scope.ServiceProvider.GetRequiredService<Hrms.Infrastructure.Persistence.HrmsDbContext>();
            hrms.StaffMembers.AddRange(staff, foreignStaff, foreignTenantDuplicateEmail);
            await hrms.SaveChangesAsync();
        }

        using var visibleUserSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            identityProbe,
            hierarchy: false,
            entityTypeKey: "identity.customer-account"
        );
        using var visibleUserResponse = await _client.SendAsync(visibleUserSearch);
        var visibleUserPage = await ReadPageAsync(visibleUserResponse);
        Assert.Equal(1, visibleUserPage.TotalCount);
        Assert.Single(visibleUserPage.Names);

        using var idnAliasUserSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            identityProbeAsciiDomain,
            hierarchy: false,
            entityTypeKey: "identity.customer-account"
        );
        using var idnAliasUserResponse = await _client.SendAsync(idnAliasUserSearch);
        var idnAliasUserPage = await ReadPageAsync(idnAliasUserResponse);
        Assert.Equal(1, idnAliasUserPage.TotalCount);
        Assert.Single(idnAliasUserPage.Names);

        using var hiddenUserSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            identityProbeAsciiDomain,
            hierarchy: false,
            LookupPermissionCache.IdentityEmailRestrictedAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var hiddenUserResponse = await _client.SendAsync(hiddenUserSearch);
        var hiddenUserPage = await ReadPageAsync(hiddenUserResponse);
        Assert.Equal(0, hiddenUserPage.TotalCount);
        Assert.Empty(hiddenUserPage.Names);

        using var scopedUserSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            identityProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var scopedUserResponse = await _client.SendAsync(scopedUserSearch);
        var scopedUserPage = await ReadPageAsync(scopedUserResponse);
        Assert.Equal(1, scopedUserPage.TotalCount);

        using var foreignUserSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            foreignIdentityProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var foreignUserResponse = await _client.SendAsync(foreignUserSearch);
        var foreignUserPage = await ReadPageAsync(foreignUserResponse);
        Assert.Equal(0, foreignUserPage.TotalCount);
        Assert.Empty(foreignUserPage.Names);

        using var visibleAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            adminProbe,
            hierarchy: false,
            entityTypeKey: "identity.admin"
        );
        using var visibleAdminResponse = await _client.SendAsync(visibleAdminSearch);
        var visibleAdminPage = await ReadPageAsync(visibleAdminResponse);
        Assert.Equal(1, visibleAdminPage.TotalCount);
        Assert.Single(visibleAdminPage.Names);

        using var idnAliasAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            adminProbeAsciiDomain,
            hierarchy: false,
            entityTypeKey: "identity.admin"
        );
        using var idnAliasAdminResponse = await _client.SendAsync(idnAliasAdminSearch);
        var idnAliasAdminPage = await ReadPageAsync(idnAliasAdminResponse);
        Assert.Equal(1, idnAliasAdminPage.TotalCount);
        Assert.Single(idnAliasAdminPage.Names);

        using var tenantVisibleAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            adminProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.admin"
        );
        using var tenantVisibleAdminResponse = await _client.SendAsync(tenantVisibleAdminSearch);
        var tenantVisibleAdminPage = await ReadPageAsync(tenantVisibleAdminResponse);
        Assert.Equal(1, tenantVisibleAdminPage.TotalCount);
        Assert.Single(tenantVisibleAdminPage.Names);

        using var foreignAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            foreignAdminProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.admin"
        );
        using var foreignAdminResponse = await _client.SendAsync(foreignAdminSearch);
        var foreignAdminPage = await ReadPageAsync(foreignAdminResponse);
        Assert.Equal(0, foreignAdminPage.TotalCount);
        Assert.Empty(foreignAdminPage.Names);

        using var platformAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            platformAdminProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.admin"
        );
        using var platformAdminResponse = await _client.SendAsync(platformAdminSearch);
        var platformAdminPage = await ReadPageAsync(platformAdminResponse);
        Assert.Equal(0, platformAdminPage.TotalCount);
        Assert.Empty(platformAdminPage.Names);

        using var hiddenAdminSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            adminProbeAsciiDomain,
            hierarchy: false,
            LookupPermissionCache.AdminEmailRestrictedAdminId,
            entityTypeKey: "identity.admin"
        );
        using var hiddenAdminResponse = await _client.SendAsync(hiddenAdminSearch);
        var hiddenAdminPage = await ReadPageAsync(hiddenAdminResponse);
        Assert.Equal(0, hiddenAdminPage.TotalCount);
        Assert.Empty(hiddenAdminPage.Names);

        using var visibleStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            staffProbe,
            hierarchy: false,
            entityTypeKey: "hrms.staff-member"
        );
        using var visibleStaffResponse = await _client.SendAsync(visibleStaffSearch);
        var visibleStaffPage = await ReadPageAsync(visibleStaffResponse);
        Assert.Equal(1, visibleStaffPage.TotalCount);
        Assert.Single(visibleStaffPage.Names);

        using var idnEquivalentStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            staffProbeAsciiDomain,
            hierarchy: false,
            entityTypeKey: "hrms.staff-member"
        );
        using var idnEquivalentStaffResponse = await _client.SendAsync(idnEquivalentStaffSearch);
        var idnEquivalentStaffPage = await ReadPageAsync(idnEquivalentStaffResponse);
        // The HRMS provider derives both U-label and A-label query aliases through the shared profile.
        // The same email exists in a foreign tenant; its row must not change this tenant's count.
        Assert.Equal(1, idnEquivalentStaffPage.TotalCount);
        Assert.Equal(["Synthetic Staff"], idnEquivalentStaffPage.Names);

        using var hiddenStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            staffProbe,
            hierarchy: false,
            LookupPermissionCache.HrmsEmailRestrictedAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var hiddenStaffResponse = await _client.SendAsync(hiddenStaffSearch);
        var hiddenStaffPage = await ReadPageAsync(hiddenStaffResponse);
        Assert.Equal(0, hiddenStaffPage.TotalCount);
        Assert.Empty(hiddenStaffPage.Names);

        using var hiddenIdnStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            staffProbeAsciiDomain,
            hierarchy: false,
            LookupPermissionCache.HrmsEmailRestrictedAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var hiddenIdnStaffResponse = await _client.SendAsync(hiddenIdnStaffSearch);
        var hiddenIdnStaffPage = await ReadPageAsync(hiddenIdnStaffResponse);
        Assert.Equal(0, hiddenIdnStaffPage.TotalCount);
        Assert.Empty(hiddenIdnStaffPage.Names);

        using var scopedStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            staffProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var scopedStaffResponse = await _client.SendAsync(scopedStaffSearch);
        var scopedStaffPage = await ReadPageAsync(scopedStaffResponse);
        Assert.Equal(1, scopedStaffPage.TotalCount);

        using var foreignStaffSearch = SearchRequest(
            tenantId,
            hierarchyPath,
            foreignStaffProbe,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var foreignStaffResponse = await _client.SendAsync(foreignStaffSearch);
        var foreignStaffPage = await ReadPageAsync(foreignStaffResponse);
        Assert.Equal(0, foreignStaffPage.TotalCount);
        Assert.Empty(foreignStaffPage.Names);

        using var hiddenUserResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            user.Id,
            hierarchy: false,
            LookupPermissionCache.IdentityEmailRestrictedAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var hiddenUserResolveResponse = await _client.SendAsync(hiddenUserResolve);
        Assert.Equal(HttpStatusCode.OK, hiddenUserResolveResponse.StatusCode);
        var hiddenUserResolveBody = await hiddenUserResolveResponse.Content.ReadAsStringAsync();
        Assert.False(
            hiddenUserResolveBody.Contains(identityProbe, StringComparison.OrdinalIgnoreCase)
        );

        using var restrictedUserResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            user.Id,
            hierarchy: false,
            LookupPermissionCache.IdentityNameRestrictedAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var restrictedUserResolveResponse = await _client.SendAsync(restrictedUserResolve);
        Assert.Equal(HttpStatusCode.NotFound, restrictedUserResolveResponse.StatusCode);

        using var missingUserResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.IdentityNameRestrictedAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var missingUserResolveResponse = await _client.SendAsync(missingUserResolve);
        Assert.Equal(HttpStatusCode.NotFound, missingUserResolveResponse.StatusCode);
        Assert.Equal(
            await missingUserResolveResponse.Content.ReadAsStringAsync(),
            await restrictedUserResolveResponse.Content.ReadAsStringAsync()
        );

        using var foreignUserResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            foreignUser.Id,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var foreignUserResolveResponse = await _client.SendAsync(foreignUserResolve);
        Assert.Equal(HttpStatusCode.NotFound, foreignUserResolveResponse.StatusCode);

        using var missingScopedUserResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.customer-account"
        );
        using var missingScopedUserResolveResponse = await _client.SendAsync(
            missingScopedUserResolve
        );
        Assert.Equal(HttpStatusCode.NotFound, missingScopedUserResolveResponse.StatusCode);
        Assert.Equal(
            await missingScopedUserResolveResponse.Content.ReadAsStringAsync(),
            await foreignUserResolveResponse.Content.ReadAsStringAsync()
        );

        using var hiddenAdminResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            admin.Id,
            hierarchy: false,
            LookupPermissionCache.AdminEmailRestrictedAdminId,
            entityTypeKey: "identity.admin"
        );
        using var hiddenAdminResolveResponse = await _client.SendAsync(hiddenAdminResolve);
        Assert.Equal(HttpStatusCode.OK, hiddenAdminResolveResponse.StatusCode);
        var hiddenAdminResolveBody = await hiddenAdminResolveResponse.Content.ReadAsStringAsync();
        Assert.False(
            hiddenAdminResolveBody.Contains(adminProbe, StringComparison.OrdinalIgnoreCase)
        );

        using var restrictedAdminResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            admin.Id,
            hierarchy: false,
            LookupPermissionCache.AdminNameRestrictedAdminId,
            entityTypeKey: "identity.admin"
        );
        using var restrictedAdminResolveResponse = await _client.SendAsync(restrictedAdminResolve);
        Assert.Equal(HttpStatusCode.NotFound, restrictedAdminResolveResponse.StatusCode);

        using var missingAdminResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.AdminNameRestrictedAdminId,
            entityTypeKey: "identity.admin"
        );
        using var missingAdminResolveResponse = await _client.SendAsync(missingAdminResolve);
        Assert.Equal(HttpStatusCode.NotFound, missingAdminResolveResponse.StatusCode);
        Assert.Equal(
            await missingAdminResolveResponse.Content.ReadAsStringAsync(),
            await restrictedAdminResolveResponse.Content.ReadAsStringAsync()
        );

        using var foreignAdminResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            foreignAdmin.Id,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.admin"
        );
        using var foreignAdminResolveResponse = await _client.SendAsync(foreignAdminResolve);
        Assert.Equal(HttpStatusCode.NotFound, foreignAdminResolveResponse.StatusCode);

        using var missingScopedAdminResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "identity.admin"
        );
        using var missingScopedAdminResolveResponse = await _client.SendAsync(
            missingScopedAdminResolve
        );
        Assert.Equal(HttpStatusCode.NotFound, missingScopedAdminResolveResponse.StatusCode);
        Assert.Equal(
            await missingScopedAdminResolveResponse.Content.ReadAsStringAsync(),
            await foreignAdminResolveResponse.Content.ReadAsStringAsync()
        );

        using var hiddenStaffResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            staff.Id,
            hierarchy: false,
            LookupPermissionCache.HrmsEmailRestrictedAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var hiddenStaffResolveResponse = await _client.SendAsync(hiddenStaffResolve);
        Assert.Equal(HttpStatusCode.OK, hiddenStaffResolveResponse.StatusCode);
        var hiddenStaffResolveBody = await hiddenStaffResolveResponse.Content.ReadAsStringAsync();
        Assert.False(
            hiddenStaffResolveBody.Contains(staffProbe, StringComparison.OrdinalIgnoreCase)
        );

        using var restrictedStaffResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            staff.Id,
            hierarchy: false,
            LookupPermissionCache.HrmsNameRestrictedAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var restrictedStaffResolveResponse = await _client.SendAsync(restrictedStaffResolve);
        Assert.Equal(HttpStatusCode.NotFound, restrictedStaffResolveResponse.StatusCode);

        using var missingStaffResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.HrmsNameRestrictedAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var missingStaffResolveResponse = await _client.SendAsync(missingStaffResolve);
        Assert.Equal(HttpStatusCode.NotFound, missingStaffResolveResponse.StatusCode);
        Assert.Equal(
            await missingStaffResolveResponse.Content.ReadAsStringAsync(),
            await restrictedStaffResolveResponse.Content.ReadAsStringAsync()
        );

        using var foreignStaffResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            foreignStaff.Id,
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var foreignStaffResolveResponse = await _client.SendAsync(foreignStaffResolve);
        Assert.Equal(HttpStatusCode.NotFound, foreignStaffResolveResponse.StatusCode);

        using var missingScopedStaffResolve = ResolveRequest(
            tenantId,
            hierarchyPath,
            Guid.NewGuid(),
            hierarchy: false,
            LookupPermissionCache.RegularAdminId,
            entityTypeKey: "hrms.staff-member"
        );
        using var missingScopedStaffResolveResponse = await _client.SendAsync(
            missingScopedStaffResolve
        );
        Assert.Equal(HttpStatusCode.NotFound, missingScopedStaffResolveResponse.StatusCode);
        Assert.Equal(
            await missingScopedStaffResolveResponse.Content.ReadAsStringAsync(),
            await foreignStaffResolveResponse.Content.ReadAsStringAsync()
        );
    }

    [Fact]
    public async Task Search_index_backfill_endpoint_requires_platform_operator_and_updates_bounded_legacy_batch()
    {
        var branchParts = NewBranch(Guid.NewGuid(), "Legacy branch");
        await using (var scope = _apiFactory.Services.CreateAsyncScope())
        {
            var organization =
                scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();
            organization.AddRange(
                branchParts.LegalEntity,
                branchParts.BusinessUnit,
                branchParts.Branch
            );
            await organization.SaveChangesAsync();

            // Simulate a row written before the normalized projection was introduced. ExecuteUpdate
            // intentionally bypasses SaveChanges projection synchronization for this legacy fixture.
            await organization
                .Branches.IgnoreQueryFilters()
                .Where(branch => branch.Id == branchParts.Branch.Id)
                .ExecuteUpdateAsync(update =>
                    update
                        .SetProperty(branch => branch.NormalizedSearchName, (string?)null)
                        .SetProperty(branch => branch.SearchProfileVersion, (int?)null)
                );
            await organization
                .BranchSearchTerms.IgnoreQueryFilters()
                .Where(term => term.BranchId == branchParts.Branch.Id)
                .ExecuteDeleteAsync();
        }

        using var unauthenticatedRequest = BackfillRequest(
            authenticated: false,
            platformOperator: false
        );
        using var unauthenticatedResponse = await _client.SendAsync(unauthenticatedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticatedResponse.StatusCode);

        using var memberRequest = BackfillRequest(authenticated: true, platformOperator: false);
        using var memberResponse = await _client.SendAsync(memberRequest);
        Assert.Equal(HttpStatusCode.Forbidden, memberResponse.StatusCode);

        using var operatorRequest = BackfillRequest(authenticated: true, platformOperator: true);
        using var operatorResponse = await _client.SendAsync(operatorRequest);
        Assert.Equal(HttpStatusCode.OK, operatorResponse.StatusCode);
        using var operatorBody = JsonDocument.Parse(
            await operatorResponse.Content.ReadAsStringAsync()
        );
        Assert.Equal(1, operatorBody.RootElement.GetProperty("updated").GetInt32());

        await using (var scope = _apiFactory.Services.CreateAsyncScope())
        {
            var organization =
                scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();
            var updatedBranch = await organization
                .Branches.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(branch => branch.Id == branchParts.Branch.Id);
            Assert.Equal(
                MultilingualSearchNormalizer.CurrentProfileVersion,
                updatedBranch.SearchProfileVersion
            );
            Assert.Equal("legacy branch", updatedBranch.NormalizedSearchName);
            Assert.NotEmpty(
                await organization
                    .BranchSearchTerms.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(term => term.BranchId == branchParts.Branch.Id)
                    .Select(term => term.Term)
                    .ToListAsync()
            );
        }

        using var repeatRequest = BackfillRequest(authenticated: true, platformOperator: true);
        using var repeatResponse = await _client.SendAsync(repeatRequest);
        Assert.Equal(HttpStatusCode.OK, repeatResponse.StatusCode);
        using var repeatBody = JsonDocument.Parse(await repeatResponse.Content.ReadAsStringAsync());
        Assert.Equal(0, repeatBody.RootElement.GetProperty("updated").GetInt32());
    }

    private HttpRequestMessage SearchRequest(
        Guid tenantId,
        string hierarchyPath,
        string search,
        bool hierarchy,
        Guid? adminId = null,
        string entityTypeKey = "organization.branch"
    )
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/entity-lookup/{entityTypeKey}?search={Uri.EscapeDataString(search)}&page=1&pageSize=20"
        );
        request.Headers.Add("X-Test-Authenticated", "true");
        request.Headers.Add(
            "X-Test-Admin-Id",
            (adminId ?? LookupPermissionCache.GrantedAdminId).ToString("D")
        );
        request.Headers.Add("X-Test-Tenant-Id", tenantId.ToString("D"));
        request.Headers.Add("X-Test-Hierarchy-Path", hierarchyPath);
        if (hierarchy)
        {
            request.Headers.Add("X-Tenant-Scope", "Hierarchy");
        }
        return request;
    }

    private HttpRequestMessage ResolveRequest(
        Guid tenantId,
        string hierarchyPath,
        Guid entityId,
        bool hierarchy,
        Guid? adminId = null,
        string entityTypeKey = "organization.branch"
    )
    {
        var encryptedId = _apiFactory
            .Services.GetRequiredService<IIdEncryptionService>()
            .Encrypt(entityId);
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/entity-lookup/{entityTypeKey}/{Uri.EscapeDataString(encryptedId)}"
        );
        request.Headers.Add("X-Test-Authenticated", "true");
        request.Headers.Add(
            "X-Test-Admin-Id",
            (adminId ?? LookupPermissionCache.GrantedAdminId).ToString("D")
        );
        request.Headers.Add("X-Test-Tenant-Id", tenantId.ToString("D"));
        request.Headers.Add("X-Test-Hierarchy-Path", hierarchyPath);
        if (hierarchy)
        {
            request.Headers.Add("X-Tenant-Scope", "Hierarchy");
        }
        return request;
    }

    private HttpRequestMessage BackfillRequest(bool authenticated, bool platformOperator)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/Branches/search-index/backfill?batchSize=1"
        );
        request.Headers.Add("X-Test-Authenticated", authenticated ? "true" : "false");
        request.Headers.Add(
            "X-Test-Admin-Id",
            (
                platformOperator
                    ? LookupPermissionCache.GrantedAdminId
                    : LookupPermissionCache.RegularAdminId
            ).ToString("D")
        );
        request.Headers.Add("X-Test-Platform-Operator", platformOperator ? "true" : "false");
        if (authenticated)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                "integration-test-token"
            );
            request.Headers.Add(
                "X-Request-Timestamp",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
            );
            request.Headers.Add("X-Request-Nonce", Guid.NewGuid().ToString("D"));
        }
        return request;
    }

    private static async Task<(int TotalCount, string[] Names)> ReadPageAsync(
        HttpResponseMessage response
    )
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected HTTP 200, received {(int)response.StatusCode}: {content}"
        );
        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;
        return (
            root.GetProperty("totalCount").GetInt32(),
            root.GetProperty("items")
                .EnumerateArray()
                .Select(item => item.GetProperty("displayName").GetString()!)
                .ToArray()
        );
    }

    private static Tenant NewTenant(
        Guid id,
        Guid createdBy,
        string name,
        string hierarchyPath,
        Guid? parentId,
        int level
    ) =>
        new()
        {
            Id = id,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
            Name = name,
            Code = $"{name}-{Guid.NewGuid():N}",
            HierarchyPath = hierarchyPath,
            ParentTenantId = parentId,
            HierarchyLevel = level,
        };

    private static (LegalEntity LegalEntity, BusinessUnit BusinessUnit, Branch Branch) NewBranch(
        Guid? tenantId,
        string name
    )
    {
        var legalEntity = new LegalEntity
        {
            Id = Guid.NewGuid(),
            Name = $"Entity {name}",
            Country = "EG",
        };
        var businessUnit = new BusinessUnit
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = $"Unit {name}",
            LegalEntityId = legalEntity.Id,
            LegalEntityNavigation = legalEntity,
        };
        var branch = new Branch
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name,
            BusinessUnitId = businessUnit.Id,
            BusinessUnitNavigation = businessUnit,
            TimeZone = "Africa/Cairo",
        };
        return (legalEntity, businessUnit, branch);
    }

    private static (Department Department, Team Team) NewTeam(
        Guid? tenantId,
        string name,
        Branch branch
    )
    {
        var department = new Department
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
            CreatedAt = DateTime.UtcNow,
            Name = $"Department {name}",
            BranchId = branch.Id,
            BranchNavigation = branch,
        };
        var team = new Team
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedBy = LookupPermissionCache.GrantedAdminId,
            CreatedAt = DateTime.UtcNow,
            Name = name,
            DepartmentId = department.Id,
            DepartmentNavigation = department,
        };
        return (department, team);
    }

    private sealed class LookupAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "OrganizationCoreLookupTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var tenantId = Request.Headers["X-Test-Tenant-Id"].ToString();
            var hierarchyPath = Request.Headers["X-Test-Hierarchy-Path"].ToString();
            var adminId = Request.Headers["X-Test-Admin-Id"].ToString();
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, adminId),
                new(ClaimTypes.Name, "organization-core-lookup-test"),
                new("admin", "true"),
                new("tenantId", tenantId),
                new("hierarchy_path", hierarchyPath),
            };
            if (Request.Headers["X-Test-Platform-Operator"] == "true")
            {
                claims.Add(new Claim(ClaimTypes.Role, "SUPER_ADMIN"));
            }
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
            );
        }
    }

    private sealed class LookupPermissionCache : IAdminPermissionCache
    {
        public static Guid GrantedAdminId { get; } =
            Guid.Parse("bc4812c5-18cc-44c4-bce9-b00114b59bc4");
        public static Guid RegularAdminId { get; } =
            Guid.Parse("796a1ec9-8c50-4c34-893c-3ed35edf6aac");
        public static Guid DeniedAdminId { get; } =
            Guid.Parse("4d7e0b72-934b-4aa6-b9a6-fb2682d1a1e0");
        public static Guid RestrictedAdminId { get; } =
            Guid.Parse("ef739299-2f60-4f30-a7dc-3e82707ea2a1");
        public static Guid IdentityEmailRestrictedAdminId { get; } =
            Guid.Parse("af739299-2f60-4f30-a7dc-3e82707ea2a1");
        public static Guid HrmsEmailRestrictedAdminId { get; } =
            Guid.Parse("bf739299-2f60-4f30-a7dc-3e82707ea2a1");
        public static Guid IdentityNameRestrictedAdminId { get; } =
            Guid.Parse("cf739299-2f60-4f30-a7dc-3e82707ea2a1");
        public static Guid HrmsNameRestrictedAdminId { get; } =
            Guid.Parse("df739299-2f60-4f30-a7dc-3e82707ea2a1");
        public static Guid AdminEmailRestrictedAdminId { get; } =
            Guid.Parse("ef739299-2f60-4f30-a7dc-3e82707ea2a2");
        public static Guid AdminNameRestrictedAdminId { get; } =
            Guid.Parse("ff739299-2f60-4f30-a7dc-3e82707ea2a2");

        public Task<HashSet<string>> GetPermissionsAsync(
            Guid adminId,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                adminId == DeniedAdminId
                    ? new HashSet<string>()
                    : new HashSet<string>([
                        "branches.view",
                        "teams.view",
                        "customer-accounts.view",
                        "admins.view",
                        "staff-members.view",
                    ])
            );

        public Task<IReadOnlyList<string>> GetRolesAsync(
            Guid adminId,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyList<string>>(
                adminId == RegularAdminId ? ["TENANT_ADMIN"] : ["SUPER_ADMIN"]
            );

        public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
            Guid adminId,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyDictionary<string, List<string>>>(
                adminId switch
                {
                    var id when id == RestrictedAdminId => new Dictionary<string, List<string>>
                    {
                        ["branches"] = [nameof(Branch.Name)],
                    },
                    var id when id == IdentityEmailRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["customer-accounts"] = [nameof(CustomerAccount.Email)],
                    },
                    var id when id == HrmsEmailRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["staffmembers"] = [nameof(StaffMember.Email)],
                    },
                    var id when id == IdentityNameRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["customer-accounts"] = [nameof(CustomerAccount.FirstName)],
                    },
                    var id when id == HrmsNameRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["staffmembers"] = [nameof(StaffMember.FirstName)],
                    },
                    var id when id == AdminEmailRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["admins"] = [nameof(global::Identity.Domain.Entities.User.Email)],
                    },
                    var id when id == AdminNameRestrictedAdminId => new Dictionary<
                        string,
                        List<string>
                    >
                    {
                        ["admins"] = [nameof(global::Identity.Domain.Entities.User.FirstName)],
                    },
                    _ => new Dictionary<string, List<string>>(),
                }
            );

        public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
            Guid adminId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

        public Task<bool> GetIsSystemProtectedAdminAsync(
            Guid adminId,
            CancellationToken ct = default
        ) => Task.FromResult(false);

        public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
            CancellationToken ct = default
        ) => Task.FromResult(new HashSet<string>());

        public Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default) =>
            Task.FromResult<Guid?>(null);

        public bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions)
        {
            permissions =
                adminId == DeniedAdminId
                    ? []
                    :
                    [
                        "branches.view",
                        "teams.view",
                        "customer-accounts.view",
                        "admins.view",
                        "staff-members.view",
                    ];
            return true;
        }

        public bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles)
        {
            roles = adminId == RegularAdminId ? ["TENANT_ADMIN"] : ["SUPER_ADMIN"];
            return true;
        }

        public bool TryGetCachedIsSystemProtectedAdmin(Guid adminId, out bool isSystemProtected)
        {
            isSystemProtected = false;
            return true;
        }

        public void PrimeCache(
            Guid adminId,
            IReadOnlyList<string> roles,
            IReadOnlyList<string> permissions,
            IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
            IReadOnlyDictionary<string, string>? permissionScopes = null,
            bool isSystemProtectedAdmin = false
        ) { }

        public void InvalidateAdmin(Guid adminId) { }

        public void InvalidateByRole(Guid roleId) { }

        public void InvalidateAll() { }
    }
}
