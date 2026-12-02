using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Hrms.Domain.Entities;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.EntityLookup;

public sealed class HrmsStaffLookupHierarchyRepositoryTests
{
    [Fact]
    public async Task Lookup_page_and_resolution_use_exact_authorized_hierarchy_scope()
    {
        var homeTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(homeTenant);
        var options = new DbContextOptionsBuilder<SqlServerHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new SqlServerHrmsDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );

        var homeStaff = CreateStaff(homeTenant, "Home Needle");
        var childStaff = CreateStaff(childTenant, "Child Needle");
        var siblingStaff = CreateStaff(siblingTenant, "Sibling Needle");
        var platformStaff = CreateStaff(null, "Platform Needle");
        var deletedChildStaff = CreateStaff(childTenant, "Deleted Needle");
        deletedChildStaff.IsDeleted = true;
        context.StaffMembers.AddRange(
            homeStaff,
            childStaff,
            siblingStaff,
            platformStaff,
            deletedChildStaff
        );
        await context.SaveChangesAsync();

        var repository = new StaffMemberRepository(context);
        Guid[] authorizedTenants = [homeTenant, childTenant];

        var (items, totalCount) = await repository.GetLookupPagedAsync(
            1,
            100,
            "Needle",
            "FirstName",
            "asc",
            authorizedTenants,
            false,
            ct: default
        );
        var resolvedChild = await repository.GetLookupByIdAsync(
            childStaff.Id,
            authorizedTenants,
            false,
            default
        );
        var rejectedSibling = await repository.GetLookupByIdAsync(
            siblingStaff.Id,
            authorizedTenants,
            false,
            default
        );
        var rejectedPlatform = await repository.GetLookupByIdAsync(
            platformStaff.Id,
            authorizedTenants,
            false,
            default
        );
        var rejectedDeleted = await repository.GetLookupByIdAsync(
            deletedChildStaff.Id,
            authorizedTenants,
            false,
            default
        );

        Assert.Equal(2, totalCount);
        Assert.Equal(
            new[] { homeStaff.Id, childStaff.Id }.OrderBy(id => id),
            items.Select(staff => staff.Id).OrderBy(id => id)
        );
        Assert.NotNull(resolvedChild);
        Assert.Null(rejectedSibling);
        Assert.Null(rejectedPlatform);
        Assert.Null(rejectedDeleted);
    }

    private static StaffMember CreateStaff(Guid? tenantId, string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = name,
            LastName = "User",
            IsActive = true,
        };
}
