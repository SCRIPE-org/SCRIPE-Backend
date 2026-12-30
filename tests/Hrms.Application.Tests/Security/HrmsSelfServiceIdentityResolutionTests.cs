using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Security;

public sealed class HrmsSelfServiceIdentityResolutionTests
{
    [Fact]
    public async Task EnsureCanAccessLoadedStaff_AllowsSelfOnlyWhenActiveStaffLookupMatches()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
            HomeBranchId = Guid.NewGuid(),
            IsActive = true,
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        SetOperationalUserPrincipal(currentUser);
        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetActiveStaffIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(staff.Id);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();

        var result = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            scopeResolver,
            currentUser,
            CancellationToken.None,
            allowSelfService: true,
            staffReader: staffReader
        );

        result.Should().BeNull();
        await staffReader
            .Received(1)
            .GetActiveStaffIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnsureCanAccessLoadedStaff_DoesNotTrustStaffIdentityUserIdWithoutActiveLink()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
            HomeBranchId = Guid.NewGuid(),
            IsActive = true,
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        SetOperationalUserPrincipal(currentUser);
        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetActiveStaffIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns((Guid?)null);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                staff.HomeBranchId!.Value,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            scopeResolver,
            currentUser,
            CancellationToken.None,
            allowSelfService: true,
            staffReader: staffReader
        );

        result.Should().NotBeNull();
        result!.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task EnsureCanAccessLoadedStaff_PersonalAccessTokenCannotUseSelfService()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
            HomeBranchId = Guid.NewGuid(),
            IsActive = true,
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        currentUser.IsPersonalAccessToken.Returns(true);
        SetOperationalUserPrincipal(currentUser);
        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetActiveStaffIdForUserAsync(tenantId, userId, Arg.Any<CancellationToken>())
            .Returns(staff.Id);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                staff.HomeBranchId!.Value,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            scopeResolver,
            currentUser,
            CancellationToken.None,
            allowSelfService: true,
            staffReader: staffReader
        );

        result.Should().NotBeNull();
        result!.Code.Should().Be(ErrorCodes.Forbidden);
        await staffReader
            .DidNotReceiveWithAnyArgs()
            .GetActiveStaffIdForUserAsync(default, default, default);
    }

    [Theory]
    [InlineData("customer_account", "pat", false)]
    [InlineData(null, null, false)]
    [InlineData("user", "api_key", true)]
    public void CanUseSelfService_RequiresAuthenticatedOperationalHuman(
        string? principalType,
        string? authMethod,
        bool isPersonalAccessToken
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(principalType == AccountPrincipalTypes.User);
        currentUser.IsPersonalAccessToken.Returns(isPersonalAccessToken);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.GetClaim(AccountPrincipalTypes.ClaimName).Returns(principalType);
        currentUser.GetClaim("auth_method").Returns(authMethod);

        HrmsBranchScopeHelper.CanUseSelfService(currentUser).Should().BeFalse();
    }

    private static void SetOperationalUserPrincipal(ICurrentUser currentUser)
    {
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsOperationalUser.Returns(true);
        currentUser.GetClaim(AccountPrincipalTypes.ClaimName).Returns(AccountPrincipalTypes.User);
    }
}
