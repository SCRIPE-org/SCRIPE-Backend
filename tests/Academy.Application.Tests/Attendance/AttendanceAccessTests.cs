using Academy.Application.Security;
using Core.Application.Abstractions;
using NSubstitute;

namespace Academy.Application.Tests.Attendance;

public sealed class AttendanceAccessTests
{
    [Theory]
    [InlineData(AttendanceAccessPolicy.View)]
    [InlineData(AttendanceAccessPolicy.Record)]
    [InlineData(AttendanceAccessPolicy.Override)]
    public void Seeded_tenant_scope_requires_assignment_without_the_unassigned_session_grant(
        string permission
    )
    {
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission(permission).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string> { [permission] = "own_tenant" }
        );

        var scope = AttendanceAccessPolicy.GetScope(user, permission);
        Assert.True(scope.Allows(branch, true));
        Assert.False(scope.Allows(branch, false));
    }

    [Fact]
    public void Supervisory_grant_allows_unassigned_sessions_while_non_supervisory_remains_restricted()
    {
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission(AttendanceAccessPolicy.View).Returns(true);
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string>
            {
                [AttendanceAccessPolicy.View] = "own_tenant",
                [SessionAccessPolicy.ViewAll] = "own_tenant",
            }
        );

        var scope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.View);
        Assert.True(scope.Allows(branch, false));

        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(false);
        var restrictedScope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.View);
        Assert.False(restrictedScope.Allows(branch, false));
        Assert.True(restrictedScope.Allows(branch, true));
    }

    [Fact]
    public void An_own_override_grant_requires_assignment_even_for_a_supervisor()
    {
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission(AttendanceAccessPolicy.Override).Returns(true);
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string>
            {
                [AttendanceAccessPolicy.Override] = "own",
                [SessionAccessPolicy.ViewAll] = "all_branches",
            }
        );

        var scope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.Override);
        Assert.True(scope.Allows(branch, true));
        Assert.False(scope.Allows(branch, false));
    }
}
