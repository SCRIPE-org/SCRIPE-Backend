using Academy.Application.Security;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Core.Application.Abstractions;
using NSubstitute;

namespace Academy.Application.Tests.Sessions;

public class TrainingSessionPolicyTests
{
    [Theory]
    [InlineData(TrainingSessionStatus.Scheduled, TrainingSessionStatus.InProgress, true)]
    [InlineData(TrainingSessionStatus.Scheduled, TrainingSessionStatus.Cancelled, true)]
    [InlineData(TrainingSessionStatus.Scheduled, TrainingSessionStatus.Completed, false)]
    [InlineData(TrainingSessionStatus.InProgress, TrainingSessionStatus.Completed, true)]
    [InlineData(TrainingSessionStatus.Completed, TrainingSessionStatus.Cancelled, false)]
    [InlineData(TrainingSessionStatus.Cancelled, TrainingSessionStatus.Scheduled, false)]
    public void Lifecycle_preserves_history(
        TrainingSessionStatus current,
        TrainingSessionStatus next,
        bool allowed
    )
    {
        Assert.Equal(allowed, TrainingSession.CanTransition(current, next));
    }

    [Fact]
    public void Concurrency_token_changes_on_every_persisted_write()
    {
        var session = new TrainingSession();
        session.AdvanceRowVersion();
        var first = session.RowVersion!.ToArray();
        session.AdvanceRowVersion();
        Assert.Equal(16, first.Length);
        Assert.False(first.SequenceEqual(session.RowVersion!));
    }

    [Fact]
    public void Role_label_and_unrelated_permission_scope_never_grant_session_access()
    {
        var tenant = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenant);
        user.HasRole("TENANT_OWNER").Returns(true);
        user.HasPermission("academy-sessions.view").Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string> { ["academy-athletes.view"] = "all_branches" }
        );
        Assert.False(
            SessionAccessPolicy.CanAccess(user, tenant, branch, "academy-sessions.view", false)
        );
    }

    [Fact]
    public void Own_assignment_is_required_even_with_branch_claim()
    {
        var tenant = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenant);
        user.HasPermission("academy-sessions.view").Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string> { ["academy-sessions.view"] = "own" }
        );
        Assert.False(
            SessionAccessPolicy.CanAccess(user, tenant, branch, "academy-sessions.view", false)
        );
        Assert.True(
            SessionAccessPolicy.CanAccess(user, tenant, branch, "academy-sessions.view", true)
        );
    }

    [Fact]
    public void Cross_tenant_is_denied_despite_all_tenant_scope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(Guid.NewGuid());
        user.HasPermission(Arg.Any<string>()).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string> { ["academy-sessions.view"] = "all_tenants" }
        );
        Assert.False(
            SessionAccessPolicy.CanAccess(
                user,
                Guid.NewGuid(),
                Guid.NewGuid(),
                "academy-sessions.view",
                true
            )
        );
    }

    [Fact]
    public void Tenant_default_view_grant_does_not_expand_coach_access()
    {
        var tenant = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenant);
        user.HasPermission(SessionAccessPolicy.View).Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string> { [SessionAccessPolicy.View] = "own_tenant" }
        );

        Assert.True(
            SessionAccessPolicy.CanAccess(user, tenant, branch, SessionAccessPolicy.View, true)
        );
        Assert.False(
            SessionAccessPolicy.CanAccess(user, tenant, branch, SessionAccessPolicy.View, false)
        );
    }

    [Fact]
    public void View_all_does_not_override_its_own_scope_and_requires_expanded_grant()
    {
        var tenant = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenant);
        user.HasPermission(SessionAccessPolicy.View).Returns(true);
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(true);
        var grants = new Dictionary<string, string>
        {
            [SessionAccessPolicy.View] = "all_tenants",
            [SessionAccessPolicy.ViewAll] = "own",
        };
        user.PermissionScopes.Returns(grants);

        Assert.False(
            SessionAccessPolicy.CanAccess(user, tenant, branch, SessionAccessPolicy.View, false)
        );
        grants[SessionAccessPolicy.ViewAll] = "own_tenant";
        Assert.True(
            SessionAccessPolicy.CanAccess(user, tenant, branch, SessionAccessPolicy.View, false)
        );
        user.HasPermission(SessionAccessPolicy.ViewAll).Returns(false);
        Assert.False(
            SessionAccessPolicy.CanAccess(user, tenant, branch, SessionAccessPolicy.View, false)
        );
    }

    [Fact]
    public void Utc_instants_remain_distinct_across_the_repeated_local_hour()
    {
        var zone = Assert.IsType<TimeZoneInfo>(TrainingSessionTime.ResolveZone("America/New_York"));
        var first = new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc);
        var second = first.AddHours(1);

        Assert.Equal(
            TimeZoneInfo.ConvertTimeFromUtc(first, zone),
            TimeZoneInfo.ConvertTimeFromUtc(second, zone)
        );
        Assert.NotEqual(zone.GetUtcOffset(first), zone.GetUtcOffset(second));
        Assert.Equal(new DateOnly(2026, 11, 1), TrainingSessionTime.LocalDate(second, zone));
        Assert.Equal(
            new DateOnly(2026, 10, 31),
            TrainingSessionTime.LocalDate(first.AddHours(-3), zone)
        );
        Assert.Null(TrainingSessionTime.ResolveZone("Invalid/Zone"));
    }
}
