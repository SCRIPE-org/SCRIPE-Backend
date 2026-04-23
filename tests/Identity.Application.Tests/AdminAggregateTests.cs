using FluentAssertions;
using Identity.Domain.Entities;
using Identity.Domain.Events;

namespace Identity.Application.Tests;

public class AdminAggregateTests
{
    [Fact]
    public void Create_WithValidData_RaisesAdminCreatedEvent()
    {
        var id = Guid.NewGuid();

        var admin = Admin.Create(
            id,
            "system_john",
            "hashed-password",
            "john@example.com",
            tenantId: null,
            isAccountActivated: true,
            mustChangePassword: false
        );

        admin.DomainEvents.Should().ContainSingle(e => e is AdminCreatedEvent);
        admin.Id.Should().Be(id);
        admin.IsSuperAdmin.Should().BeTrue();
    }

    [Fact]
    public void Create_WithEmptyUsername_Throws()
    {
        var act = () =>
            Admin.Create(
                Guid.NewGuid(),
                "",
                "hashed-password",
                "john@example.com",
                tenantId: null,
                isAccountActivated: true,
                mustChangePassword: false
            );

        act.Should().Throw<ArgumentException>().WithParameterName("username");
    }

    [Fact]
    public void AssignRole_WhenCalledTwice_DoesNotDuplicate()
    {
        var roleId = Guid.NewGuid();
        var admin = Admin.Create(
            Guid.NewGuid(),
            "tenant_jane",
            "hashed-password",
            "jane@example.com",
            tenantId: Guid.NewGuid(),
            isAccountActivated: true,
            mustChangePassword: false
        );

        admin.AssignRole(roleId, admin.TenantId);
        admin.AssignRole(roleId, admin.TenantId);

        admin.AdminRoles.Should().HaveCount(1);
        admin.DomainEvents.Count(e => e is AdminRoleAssignedEvent).Should().Be(1);
    }

    [Fact]
    public void AssignUserGroup_WhenCalledTwice_DoesNotDuplicate()
    {
        var groupId = Guid.NewGuid();
        var admin = Admin.Create(
            Guid.NewGuid(),
            "tenant_jane",
            "hashed-password",
            "jane@example.com",
            tenantId: Guid.NewGuid(),
            isAccountActivated: true,
            mustChangePassword: false
        );

        admin.AssignUserGroup(groupId);
        admin.AssignUserGroup(groupId);

        admin.AdminUserGroups.Should().HaveCount(1);
        admin.DomainEvents.Count(e => e is AdminUserGroupAssignedEvent).Should().Be(1);
    }
}
