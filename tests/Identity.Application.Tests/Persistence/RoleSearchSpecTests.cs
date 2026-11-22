using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

public sealed class RoleSearchSpecTests
{
    [Fact]
    public void ToExpression_ShouldMatchMixedCaseNameCodeAndDescriptionsCaseInsensitively()
    {
        var eveningDeskRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Evening Desk Clerk - AHLY",
            NameAr = "موظف استقبال مسائي - الأهلي",
            Code = "T_AHLY_EVENING_DESK",
            DescriptionEn = "Handles Evening Check-Ins",
            DescriptionAr = "إدارة تسجيل الدخول المسائي",
        };
        var partialNullRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Venue Manager",
            NameAr = "مدير المنشأة",
            Code = "VENUE_MANAGER",
            DescriptionEn = null,
            DescriptionAr = null,
        };

        var compiledMixedCase = new RoleSearchSpec("Evening Desk Clerk - AHLY")
            .ToExpression()
            .Compile();
        var compiledUpperCode = new RoleSearchSpec("t_ahly_evening").ToExpression().Compile();
        var compiledDescEn = new RoleSearchSpec("EVENING CHECK-INS").ToExpression().Compile();
        var compiledDescAr = new RoleSearchSpec("تسجيل الدخول").ToExpression().Compile();

        compiledMixedCase(eveningDeskRole).Should().BeTrue();
        compiledMixedCase(partialNullRole).Should().BeFalse();

        compiledUpperCode(eveningDeskRole).Should().BeTrue();
        compiledUpperCode(partialNullRole).Should().BeFalse();

        compiledDescEn(eveningDeskRole).Should().BeTrue();
        compiledDescEn(partialNullRole).Should().BeFalse();

        compiledDescAr(eveningDeskRole).Should().BeTrue();
        compiledDescAr(partialNullRole).Should().BeFalse();
    }

    [Fact]
    public async Task GetPagedAsync_And_SearchByNameAsync_ShouldLowercaseColumnsAndMatchMixedCase_OnRelationalDb()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Al-Ahly Sporting Club",
                Code = "AHLY",
            }
        );

        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Evening Desk Clerk - AHLY",
            NameAr = "موظف استقبال مسائي - الأهلي",
            Code = "T_AHLY_EVENING_DESK",
            DescriptionEn = "Front desk evening shifts",
            Priority = 50,
        };
        var otherRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Finance Auditor",
            NameAr = "مدقق مالي",
            Code = "T_AHLY_FINANCE",
            DescriptionEn = "Audits ledger transactions",
            Priority = 60,
        };
        db.Roles.AddRange(targetRole, otherRole);
        await db.SaveChangesAsync();

        var generatedSql = db
            .Roles.Where(new RoleSearchSpec("Evening Desk Clerk - AHLY"))
            .ToQueryString();
        generatedSql.Should().Contain("lower(");

        var repo = new RoleRepository(db);

        var (pagedItems, totalCount) = await repo.GetPagedAsync(
            page: 1,
            pageSize: 20,
            tenantId: tenantId,
            search: "Evening Desk Clerk - AHLY",
            accessibleTenantIds: [tenantId],
            strictTenantFilter: true
        );
        totalCount.Should().Be(1);
        pagedItems.Should().ContainSingle().Which.Id.Should().Be(targetRole.Id);

        var (codeItems, codeCount) = await repo.GetPagedAsync(
            page: 1,
            pageSize: 20,
            tenantId: tenantId,
            search: "t_ahly_evening_desk",
            accessibleTenantIds: [tenantId],
            strictTenantFilter: true
        );
        codeCount.Should().Be(1);
        codeItems.Should().ContainSingle().Which.Id.Should().Be(targetRole.Id);

        var quickSearch = await repo.SearchByNameAsync("EVENING DESK");
        quickSearch.Should().ContainSingle().Which.Id.Should().Be(targetRole.Id);
    }
}
