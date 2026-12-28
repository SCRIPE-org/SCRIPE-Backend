using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Infrastructure.Persistence.Repositories;
using Identity.Application.Queries.Audit;
using Identity.Application.Queries.CustomerAccount;
using Identity.Application.Queries.Role;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.Account;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Queries;

/// <summary>
/// Verifies allowlisted server-side sorting, tie-breaking, and unknown-key fallback for
/// Users, Roles, Tenants, and Audit Logs.
/// </summary>
public sealed class IdentityTenancyAndAuditSortingTests
{
    [Fact]
    public async Task UserRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var dbName = $"identity-users-sort-{Guid.NewGuid():N}";
        var baseTime = new DateTime(2026, 4, 1, 8, 0, 0, DateTimeKind.Utc);
        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idMid = new Guid("00000000-0000-0000-0000-000000000003");

        await using (var seedDb = IdentityTestDbContextFactory.Create(tenantId, dbName))
        {
            var customerAccountHigh = new CustomerAccount
            {
                Id = idHigh,
                TenantId = tenantId,
                Username = "charlie",
                FirstName = "Same",
                LastName = "Person",
                Email = "c@example.com",
                PasswordHash = "hash",
                IsActive = true,
            };
            var customerAccountLow = new CustomerAccount
            {
                Id = idLow,
                TenantId = tenantId,
                Username = "alpha",
                FirstName = "Same",
                LastName = "Person",
                Email = "a@example.com",
                PasswordHash = "hash",
                IsActive = false,
            };
            var customerAccountMid = new CustomerAccount
            {
                Id = idMid,
                TenantId = tenantId,
                Username = "bravo",
                FirstName = "Zed",
                LastName = "User",
                Email = "b@example.com",
                PasswordHash = "hash",
                IsActive = true,
            };
            seedDb.CustomerAccounts.AddRange(
                customerAccountHigh,
                customerAccountLow,
                customerAccountMid
            );
            await seedDb.SaveChangesAsync();

            customerAccountHigh.CreatedAt = baseTime.AddHours(1);
            customerAccountLow.CreatedAt = baseTime.AddHours(3);
            customerAccountMid.CreatedAt = baseTime.AddHours(2);
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = IdentityTestDbContextFactory.Create(tenantId, dbName);
        var repo = new CustomerAccountRepository(readDb);

        var (ascCustomerAccounts, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "username",
            "asc"
        );
        ascCustomerAccounts
            .Select(x => x.Username)
            .Should()
            .ContainInOrder("alpha", "bravo", "charlie");

        var (descCustomerAccounts, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "username",
            "DESC"
        );
        descCustomerAccounts
            .Select(x => x.Username)
            .Should()
            .ContainInOrder("charlie", "bravo", "alpha");

        var (tieCustomerAccounts, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "name",
            "asc"
        );
        tieCustomerAccounts.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idMid);

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, null, "badKey", "asc");
        fallback.Select(x => x.Username).Should().ContainInOrder("alpha", "bravo", "charlie");
    }

    [Fact]
    public async Task RoleRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var dbName = $"identity-roles-sort-{Guid.NewGuid():N}";
        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");

        await using (var seedDb = IdentityTestDbContextFactory.Create(tenantId, dbName))
        {
            seedDb.Roles.AddRange(
                new Role
                {
                    Id = idHigh,
                    TenantId = tenantId,
                    NameEn = "Beta",
                    NameAr = "باء",
                    Code = "BETA",
                    Priority = 20,
                },
                new Role
                {
                    Id = idLow,
                    TenantId = tenantId,
                    NameEn = "Alpha",
                    NameAr = "ألف",
                    Code = "ALPHA",
                    Priority = 20,
                },
                new Role
                {
                    Id = idThird,
                    TenantId = tenantId,
                    NameEn = "Gamma",
                    NameAr = "جيم",
                    Code = "GAMMA",
                    Priority = 5,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = IdentityTestDbContextFactory.Create(tenantId, dbName);
        var repo = new RoleRepository(readDb);

        var (ascCode, _) = await repo.GetPagedAsync(
            1,
            20,
            tenantId,
            null,
            null,
            true,
            "code",
            "asc"
        );
        ascCode.Select(x => x.Code).Should().ContainInOrder("ALPHA", "BETA", "GAMMA");

        var (descCode, _) = await repo.GetPagedAsync(
            1,
            20,
            tenantId,
            null,
            null,
            true,
            "code",
            "desc"
        );
        descCode.Select(x => x.Code).Should().ContainInOrder("GAMMA", "BETA", "ALPHA");

        var (tiePriority, _) = await repo.GetPagedAsync(
            1,
            20,
            tenantId,
            null,
            null,
            true,
            "priority",
            "desc"
        );
        tiePriority.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var (fallback, _) = await repo.GetPagedAsync(
            1,
            20,
            tenantId,
            null,
            null,
            true,
            "unknown",
            "desc"
        );
        fallback.Select(x => x.Code).Should().ContainInOrder("GAMMA", "ALPHA", "BETA");
    }

    [Fact]
    public async Task TenantRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var dbName = $"identity-tenants-sort-{Guid.NewGuid():N}";
        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");

        await using (var seedDb = IdentityTestDbContextFactory.Create(null, dbName))
        {
            seedDb.Tenants.AddRange(
                new Identity.Domain.Entities.Tenant
                {
                    Id = idHigh,
                    Name = "Zed Org",
                    Code = "ZED",
                    HierarchyLevel = 1,
                },
                new Identity.Domain.Entities.Tenant
                {
                    Id = idLow,
                    Name = "Alpha Org",
                    Code = "ALPHA",
                    HierarchyLevel = 1,
                },
                new Identity.Domain.Entities.Tenant
                {
                    Id = idThird,
                    Name = "Root Org",
                    Code = "ROOT",
                    HierarchyLevel = 0,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = IdentityTestDbContextFactory.Create(null, dbName);
        var repo = new TenantRepository(readDb);

        var (ascName, _) = await repo.GetPagedAsync(1, 20, null, null, null, "name", "asc");
        ascName.Select(x => x.Code).Should().ContainInOrder("ALPHA", "ROOT", "ZED");

        var (descCode, _) = await repo.GetPagedAsync(1, 20, null, null, null, "code", "desc");
        descCode.Select(x => x.Code).Should().ContainInOrder("ZED", "ROOT", "ALPHA");

        var (tieLevel, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            null,
            "hierarchyLevel",
            "desc"
        );
        tieLevel.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var (fallback, _) = await repo.GetPagedAsync(1, 20, null, null, null, "bad", "desc");
        fallback.Select(x => x.Code).Should().ContainInOrder("ROOT", "ALPHA", "ZED");
    }

    [Fact]
    public async Task PiiReportIncludesCustomerAccountsAndHistoricalUsersOnlyForScopedTenant()
    {
        var tenant = Guid.NewGuid();
        var start = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseInMemoryDatabase($"customer-audit-{Guid.NewGuid():N}")
            .Options;
        await using var db = new InMemoryAuditDbContext(options);

        AuditLog Entry(string entity, Guid scope, string action) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = scope,
                EventType = action,
                EntityType = entity,
                Username = "audit-test",
                IsSuccess = true,
                Timestamp = start,
            };
        db.AuditLogs.AddRange(
            Entry("CustomerAccount", tenant, AuditEventTypes.Update),
            Entry("User", tenant, AuditEventTypes.Request),
            Entry("Admin", tenant, AuditEventTypes.Request),
            Entry("CustomerAccount", Guid.NewGuid(), AuditEventTypes.Update),
            Entry("CustomerAccount", tenant, AuditEventTypes.Delete),
            Entry("Lead", tenant, AuditEventTypes.Update)
        );
        await db.SaveChangesAsync();

        var result = await new AuditLogRepository(db).GetComplianceReportAsync(
            ComplianceReportType.PIIAccessLog,
            [tenant],
            start,
            start.AddHours(1)
        );

        result.Entries.Count.Should().Be(3);
        result
            .Entries.Select(e => e.EntityType)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Should()
            .ContainInOrder("Admin", "CustomerAccount", "User");
    }

    [Fact]
    public async Task AuditLogRepository_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<InMemoryAuditDbContext>()
            .UseInMemoryDatabase($"audit-sort-{Guid.NewGuid():N}")
            .Options;

        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");
        var baseTime = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        await using (var seedDb = new InMemoryAuditDbContext(options))
        {
            seedDb.AuditLogs.AddRange(
                new AuditLog
                {
                    Id = idHigh,
                    TenantId = tenantId,
                    EventType = "Update",
                    EntityType = "Lead",
                    Username = "same",
                    IsSuccess = true,
                    Timestamp = baseTime.AddMinutes(1),
                },
                new AuditLog
                {
                    Id = idLow,
                    TenantId = tenantId,
                    EventType = "Create",
                    EntityType = "Account",
                    Username = "same",
                    IsSuccess = false,
                    Timestamp = baseTime.AddMinutes(3),
                },
                new AuditLog
                {
                    Id = idThird,
                    TenantId = tenantId,
                    EventType = "Delete",
                    EntityType = "User",
                    Username = "zoe",
                    IsSuccess = true,
                    Timestamp = baseTime.AddMinutes(2),
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = new InMemoryAuditDbContext(options);
        var repo = new AuditLogRepository(readDb);

        var ascEntity = await repo.GetPagedAsync(
            new AuditLogFilter
            {
                TenantIds = [tenantId],
                SortBy = "entityName",
                SortDirection = "asc",
            },
            1,
            20
        );
        ascEntity
            .Items.Select(x => x.EntityType)
            .Should()
            .ContainInOrder("Account", "Lead", "User");

        var descEvent = await repo.GetPagedAsync(
            new AuditLogFilter
            {
                TenantIds = [tenantId],
                SortBy = "eventType",
                SortDirection = "desc",
            },
            1,
            20
        );
        descEvent
            .Items.Select(x => x.EventType)
            .Should()
            .ContainInOrder("Update", "Delete", "Create");

        var tieUsername = await repo.GetPagedAsync(
            new AuditLogFilter
            {
                TenantIds = [tenantId],
                SortBy = "username",
                SortDirection = "asc",
            },
            1,
            20
        );
        tieUsername.Items.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var fallback = await repo.GetPagedAsync(
            new AuditLogFilter
            {
                TenantIds = [tenantId],
                SortBy = "invalid",
                SortDirection = "asc",
            },
            1,
            20
        );
        fallback.Items.Select(x => x.Id).Should().ContainInOrder(idLow, idThird, idHigh);
    }

    [Fact]
    public async Task IdentityAndAuditHandlers_ForwardSortParameters()
    {
        var dataScope = Substitute.For<IDataScopeService>();
        var tenantId = Guid.NewGuid();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<List<Identity.Application.DTOs.CustomerAccount.CustomerAccountListResponse>>(
                Arg.Any<object>()
            )
            .Returns([]);
        mapper
            .Map<List<Identity.Application.DTOs.Role.RoleListItemResponse>>(Arg.Any<object>())
            .Returns([]);
        mapper
            .Map<List<Identity.Application.DTOs.Tenant.TenantListResponse>>(Arg.Any<object>())
            .Returns([]);

        var customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .GetPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                "username",
                "asc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CustomerAccount>(), 0));
        var customerAccountHandler = new GetCustomerAccountsQueryHandler(
            customerAccountRepo,
            dataScope,
            mapper
        );
        (
            await customerAccountHandler.Handle(
                new GetCustomerAccountsQuery(1, 20, SortBy: "username", SortDirection: "asc"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var roleRepo = Substitute.For<IRoleRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermission("roles.view").Returns(true);
        currentUser.HasPermissionForTenant("roles.view", tenantId).Returns(true);
        currentUser.CanAccessTenant(Arg.Any<Guid?>()).Returns(true);
        roleRepo
            .GetPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                false,
                "code",
                "desc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Role>(), 0));
        roleRepo
            .GetPagedAsync(
                1,
                20,
                tenantId,
                null,
                null,
                true,
                "nameEn",
                "asc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Role>(), 0));

        var rolesHandler = new GetRolesQueryHandler(
            roleRepo,
            Substitute.For<IIdEncryptionService>(),
            dataScope,
            currentUser,
            mapper
        );
        (
            await rolesHandler.Handle(
                new GetRolesQuery(SortBy: "code", SortDirection: "desc"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var curRolesHandler = new GetCurrentTenantRolesQueryHandler(roleRepo, currentUser, mapper);
        (
            await curRolesHandler.Handle(
                new GetCurrentTenantRolesQuery(SortBy: "nameEn", SortDirection: "asc"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var tenantRepo = Substitute.For<ITenantRepository>();
        currentUser.IsSystemProtectedUser.Returns(true);
        currentUser.HasPermission("tenants.view").Returns(true);
        tenantRepo
            .GetPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                "name",
                "asc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Identity.Domain.Entities.Tenant>(), 0));
        var pricing = Substitute.For<ISubscriptionPricingSummary>();
        pricing
            .GetForTenantsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, TenantPricingSummaryDto>());
        var tenantsHandler = new GetTenantsQueryHandler(
            tenantRepo,
            Substitute.For<IIdEncryptionService>(),
            dataScope,
            currentUser,
            mapper,
            pricing,
            Substitute.For<ILocalizer>()
        );
        (
            await tenantsHandler.Handle(
                new GetTenantsQuery(SortBy: "name", SortDirection: "asc"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        var auditRepo = Substitute.For<IAuditLogRepository>();
        auditRepo
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f => f.SortBy == "timestamp" && f.SortDirection == "asc"),
                1,
                20,
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>([], 0, 1, 20));
        var auditHandler = new GetAuditLogsQueryHandler(
            auditRepo,
            dataScope,
            Substitute.For<IIdEncryptionService>()
        );
        (
            await auditHandler.Handle(
                new GetAuditLogsQuery(SortBy: "timestamp", SortDirection: "asc"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }
}
