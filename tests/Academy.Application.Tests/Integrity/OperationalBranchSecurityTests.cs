using Core.Application.Abstractions;
using Academy.Application.Security;
using NSubstitute;
using AstraFlow.Assertions;

namespace Academy.Application.Tests.Integrity;

public class OperationalBranchSecurityTests
{
    [Fact]
    public void CanAccessBranch_BlanketPermissionsWithoutAdminOrScope_IsDeniedFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var targetBranchId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.CanAccessTenant(tenantId).Returns(true);
        // Stripped admin roles
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsSuperAdmin.Returns(false);
        user.HasRole("TenantAdmin").Returns(false);
        user.HasRole("TENANT_ADMIN").Returns(false);
        user.HasRole("TENANT_OWNER").Returns(false);

        // Possesses general view and create permissions, but lacks branch grant / scope
        user.HasPermission("academy-programs.create").Returns(true);
        user.HasPermission("academy-programs.manage").Returns(true);
        user.HasPermission("academy-overview.view").Returns(true);
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        user.GetClaim("branch_id").Returns((string?)null);

        // Act: Evaluate access to unassigned branch without grant or matching home branch
        var result = MultiBranchScopeEvaluator.CanAccessBranch(
            user, tenantId, targetBranchId, staffHomeBranchId: null, explicitBranchGrants: null);

        // Assert: Blanket permissions must NOT grant tenant-wide branch access
        result.Should().BeFalse("General program permissions do not confer tenant-wide operational branch access");
    }

    [Fact]
    public void CanAccessBranch_WithExplicitBranchGrant_IsAllowed()
    {
        var tenantId = Guid.NewGuid();
        var targetBranchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsSuperAdmin.Returns(false);
        user.HasRole("TenantAdmin").Returns(false);
        user.PermissionScopes.Returns(new Dictionary<string, string>());

        var explicitGrants = new List<Guid> { targetBranchId };

        var result = MultiBranchScopeEvaluator.CanAccessBranch(
            user, tenantId, targetBranchId, staffHomeBranchId: otherBranchId, explicitBranchGrants: explicitGrants);

        result.Should().BeTrue("Explicit server-resolved operational grant permits access");
    }

    [Fact]
    public void CanAccessBranch_WithMatchingClaimBranchId_IsAllowed()
    {
        var tenantId = Guid.NewGuid();
        var targetBranchId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.CanAccessTenant(tenantId).Returns(true);
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsSuperAdmin.Returns(false);
        user.HasRole("TenantAdmin").Returns(false);
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        user.GetClaim("branch_id").Returns(targetBranchId.ToString());

        var result = MultiBranchScopeEvaluator.CanAccessBranch(
            user, tenantId, targetBranchId, staffHomeBranchId: null, explicitBranchGrants: null);

        result.Should().BeTrue("User claim branch_id matches target branch");
    }

    [Fact]
    public void CanAccessBranch_CrossTenantAccess_StrictlyRejectedFailClosed()
    {
        var targetTenantId = Guid.NewGuid();
        var targetBranchId = Guid.NewGuid();

        var user = Substitute.For<ICurrentUser>();
        user.CanAccessTenant(targetTenantId).Returns(false); // Horizontal IDOR prevention
        user.IsSuperAdmin.Returns(true);

        var result = MultiBranchScopeEvaluator.CanAccessBranch(
            user, targetTenantId, targetBranchId);

        result.Should().BeFalse("Cross-tenant access must strictly fail closed");
    }
}
